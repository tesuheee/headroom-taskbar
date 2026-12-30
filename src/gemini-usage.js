// Runs inside the signed-in gemini.google.com page and reports the limits that its usage page shows.
// There is no public usage API: this repeats the query of the usage page itself.
(async () => {
  const report = (result) => window.chrome.webview.postMessage(JSON.stringify(result));
  const SIGNATURE = "2/5lDNmBrHIZkSoin7wYb4bP/STTnKMgWgTsrorauoKeg=";
  const VARIABLES = {
    g1Request: { entrypoints: ["GEMINI_USAGE_SETTINGS_UPGRADE_BANNER"] },
    workspaceRequest: { recommendationsForSurfaceRequests: [] },
    includeUsageLimits: true,
  };
  const DENIED = [7, 16]; // gRPC permission denied and unauthenticated

  const usageOf = (viewer) => {
    const limits = viewer.if_can_see_usage_limits;
    return (limits && limits.rpcs && limits.rpcs.getUsageInfo) || (viewer.rpcs && viewer.rpcs.getUsageInfo);
  };
  const isDenied = (entry) =>
    (entry.errors || []).some((e) => e.extensions && e.extensions.status && DENIED.includes(e.extensions.status.code));
  const windowOf = (pools, type) => {
    const pool = pools.find((p) => p && p.poolType === type);
    if (!pool || typeof pool.percentageUsed !== "number") return undefined;
    return { percentUsed: pool.percentageUsed * 100, resetsAt: pool.gxu && pool.gxu.windowRefreshesAt };
  };

  try {
    if (location.hostname !== "gemini.google.com") return report({ state: "signed_out" });
    const response = await fetch(
      "/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery?query_signature=" +
        encodeURIComponent(SIGNATURE) + "&variables=" + encodeURIComponent(JSON.stringify(VARIABLES)),
      { redirect: "manual" });
    if (response.type === "opaqueredirect" || response.status === 401 || response.status === 403)
      return report({ state: "signed_out" });
    if (response.status === 400 || response.status === 404)
      return report({ state: "changed", detail: "HTTP " + response.status });
    if (!response.ok) return report({ state: "error", status: response.status });

    const text = await response.text();
    if (text.trimStart().startsWith("<")) return report({ state: "signed_out" });
    // The answer is a list of chunks behind a prefix that keeps it from running as a script.
    const chunks = JSON.parse(text.trim().replace(/^\)\]\}'\s*/, ""));
    const entries = (Array.isArray(chunks) ? chunks : [chunks]).filter((c) => c && c.data && "viewer" in c.data);
    for (const entry of entries) {
      const usage = entry.data.viewer && usageOf(entry.data.viewer);
      if (!usage || !Array.isArray(usage.pools)) continue;
      const fiveHour = windowOf(usage.pools, "GXU_FIVE_HOURLY");
      const weekly = windowOf(usage.pools, "GXU_WEEKLY");
      if (fiveHour || weekly) return report({ state: "ok", fiveHour, weekly });
      return report({ state: "changed", detail: "no usage windows for this account" });
    }
    if (entries.some((entry) => entry.data.viewer === null || isDenied(entry))) return report({ state: "signed_out" });
    report({ state: "changed", detail: "no usage in the response" });
  } catch (error) {
    report({ state: "error", detail: String(error) });
  }
})();
