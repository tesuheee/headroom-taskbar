// Runs inside the signed-in muse.ai page and reports the usage that its settings dialog shows.
// muse.ai has no usage API: the dialog calls a Next.js server action whose ID changes with every deploy.
(async () => {
  const report = (result) => window.chrome.webview.postMessage(JSON.stringify(result));
  const ACTION_KEY = "headroom.subscriptionAction";
  const isSignedOut = (text) => /"prelude":\{"user":\{"kind":"loggedOut"/.test(text.replace(/\\+"/g, '"'));

  const chunkPaths = (text) =>
    [...new Set(text.match(/static\/(?:immutable\/)?chunks\/[\w~.-]+\.js/g) || [])].map((path) => "/_next/" + path);
  const loadChunks = async (paths) =>
    (await Promise.all(paths.map((path) =>
      fetch(path).then((r) => (r.ok ? r.text() : "")).catch(() => "")))).join("\n");
  const findAction = (text) => (/"([0-9a-f]{40,})",[^"]{0,200}"fetchSubscriptionAction"/.exec(text) || [])[1];

  const discoverAction = async (html) => {
    const paths = chunkPaths(html).slice(0, 192);
    let seen = "";
    for (let i = 0; i < paths.length; i += 8) {
      const text = await loadChunks(paths.slice(i, i + 8));
      const action = findAction(text);
      if (action) return action;
      seen += "\n" + text;
    }
    // Some deploys keep the action in the settings dialog's lazy module, which a loader entry lists by its chunks.
    const module = (/\.A\((\d+)\)\.then\(\(\{[^}]*Settings/.exec(seen) || [])[1];
    const loader = module &&
      new RegExp("[,{\\[]" + module + ",\\w+=>\\{\\w+\\.v\\(\\w+=>Promise\\.all\\(\\[([^\\]]*)").exec(seen);
    return loader ? findAction(await loadChunks(chunkPaths(loader[1]).slice(0, 32))) : undefined;
  };

  const callAction = (action) =>
    fetch("/", {
      method: "POST",
      redirect: "manual",
      headers: { Accept: "text/x-component", "Next-Action": action, "Content-Type": "text/plain;charset=UTF-8" },
      body: JSON.stringify([{ includeAgreement: true }]),
    });

  try {
    if (location.hostname !== "muse.ai") return report({ state: "signed_out" });

    let action = localStorage.getItem(ACTION_KEY);
    let response = action ? await callAction(action) : null;
    if (!response || [400, 404, 409].includes(response.status)) {
      const page = await fetch("/", { redirect: "manual", headers: { Accept: "text/html" } });
      if (page.type === "opaqueredirect") return report({ state: "signed_out" });
      if (!page.ok) return report({ state: "error", status: page.status });
      const html = await page.text();
      if (isSignedOut(html)) return report({ state: "signed_out" });
      action = await discoverAction(html);
      if (!action) return report({ state: "changed", detail: "subscription action not found" });
      response = await callAction(action);
    }
    if (response.type === "opaqueredirect" || response.status === 401 || response.status === 403)
      return report({ state: "signed_out" });
    if (!response.ok) return report({ state: "error", status: response.status });

    const text = await response.text();
    if (isSignedOut(text)) return report({ state: "signed_out" });
    // The response is a list of rows such as `1:{...}`; the subscription is in the row that carries `success`.
    for (const line of text.split("\n")) {
      const row = /^[0-9a-f]+:(\{.*\})\s*$/.exec(line);
      let value;
      try { value = row && JSON.parse(row[1]); } catch (e) { continue; }
      const usage = value && value.success === true && value.subscription && value.subscription.usage;
      if (!usage || typeof usage.percentUsed !== "number") continue;
      localStorage.setItem(ACTION_KEY, action);
      return report({
        state: "ok",
        percentUsed: usage.percentUsed,
        resetsAt: usage.resetsAt,
        usageLabel: value.subscription.usageRowValueLabel,
        // Additional tokens, bought or earned, are a balance of their own next to the weekly quota.
        topupBalance: value.subscription.topupBalance,
        topupTotal: value.subscription.topupTotal,
        topupLabel: value.subscription.topupRowValueLabel,
      });
    }
    localStorage.removeItem(ACTION_KEY);
    report({ state: "changed", detail: "no usage in the response" });
  } catch (error) {
    report({ state: "error", detail: String(error) });
  }
})();
