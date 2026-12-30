using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Headroom
{
    // The companies' own marks, as absolute SVG path data (M, L, C and Z only) in a 24-unit box.
    static class ServiceLogo
    {
        const float ViewBox = 24;

        public static Bitmap Render(string service, int size, Theme theme)
        {
            var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Draw(g, service, new RectangleF(0.5f, 0.5f, size - 1, size - 1), theme);
            }
            return bitmap;
        }

        public static void Draw(Graphics g, string service, RectangleF box, Theme theme)
        {
            using (var path = Parse(service == "Claude" ? ClaudePath : service == "Muse" ? MusePath : service == "Gemini" ? GeminiPath : OpenAIPath))
            using (var matrix = new Matrix(box.Width / ViewBox, 0, 0, box.Height / ViewBox, box.X, box.Y))
            using (var brush = LogoBrush(service, box, theme))
            {
                path.Transform(matrix);
                g.FillPath(brush, path);
                if (service == "Gemini") TintGeminiPoints(g, path, box);
            }
        }

        static Brush LogoBrush(string service, RectangleF box, Theme theme)
        {
            if (service == "Claude") return new SolidBrush(Color.FromArgb(217, 119, 87));
            if (service == "Muse")
                return new LinearGradientBrush(box, Color.FromArgb(0, 82, 230), Color.FromArgb(0, 125, 253), LinearGradientMode.ForwardDiagonal)
                {
                    WrapMode = WrapMode.TileFlipXY
                };
            if (service == "Gemini") return new SolidBrush(Color.FromArgb(66, 133, 244));
            return new SolidBrush(theme.IsLight ? Color.Black : Color.White);
        }

        // Red, yellow and green points on the blue mark: each color fades out toward the center.
        static void TintGeminiPoints(Graphics g, GraphicsPath path, RectangleF box)
        {
            box.Inflate(1, 1);
            FillFading(g, path, box, LinearGradientMode.Horizontal, Color.FromArgb(251, 188, 5), Color.FromArgb(66, 133, 244));
            FillFading(g, path, box, LinearGradientMode.Vertical, Color.FromArgb(234, 67, 53), Color.FromArgb(52, 168, 83));
        }

        static void FillFading(Graphics g, GraphicsPath path, RectangleF box, LinearGradientMode mode, Color start, Color end)
        {
            using (var brush = new LinearGradientBrush(box, start, end, mode))
            {
                brush.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { start, start, Color.FromArgb(0, start), Color.FromArgb(0, end), end, end },
                    Positions = new[] { 0f, .15f, .45f, .55f, .85f, 1f }
                };
                g.FillPath(brush, path);
            }
        }

        static GraphicsPath Parse(string data)
        {
            var path = new GraphicsPath(FillMode.Winding);
            string[] tokens = data.Split(' ');
            var current = PointF.Empty;
            for (int i = 0; i < tokens.Length;)
            {
                char command = tokens[i][0];
                if (command == 'Z')
                {
                    path.CloseFigure();
                    i++;
                    continue;
                }
                tokens[i] = tokens[i].Substring(1);
                var points = new PointF[command == 'C' ? 3 : 1];
                for (int p = 0; p < points.Length; p++, i += 2)
                    points[p] = new PointF(Number(tokens[i]), Number(tokens[i + 1]));
                if (command == 'M') path.StartFigure();
                else if (command == 'L') path.AddLine(current, points[0]);
                else path.AddBezier(current, points[0], points[1], points[2]);
                current = points[points.Length - 1];
            }
            return path;
        }

        static float Number(string text)
        {
            return float.Parse(text, CultureInfo.InvariantCulture);
        }

        const string ClaudePath =
            "M4.71 15.96 L9.43 13.31 L9.51 13.08 L9.43 12.95 L9.2 12.95 L8.41 12.9 L5.71 12.83 L3.37 12.73 L1.11 12.61 L0.54 12.49 " +
            "L0 11.78 L0.06 11.43 L0.54 11.11 L1.22 11.17 L2.74 11.27 L5.02 11.43 L6.67 11.53 L9.12 11.78 L9.51 11.78 L9.56 11.63 " +
            "L9.43 11.53 L9.33 11.43 L6.97 9.84 L4.42 8.15 L3.08 7.18 L2.36 6.69 L1.99 6.22 L1.83 5.22 L2.49 4.49 L3.37 4.55 L3.6 " +
            "4.61 L4.49 5.3 L6.4 6.78 L8.89 8.61 L9.25 8.91 L9.4 8.81 L9.42 8.74 L9.25 8.46 L7.9 6.02 L6.45 3.53 L5.81 2.5 L5.64 " +
            "1.88 C5.57 1.64 5.54 1.39 5.53 1.15 L6.28 0.13 L6.7 0 L7.69 0.13 L8.11 0.5 L8.73 1.91 L9.73 4.14 L11.29 7.17 L11.74 " +
            "8.07 L11.99 8.9 L12.08 9.16 L12.24 9.16 L12.24 9.01 L12.36 7.3 L12.6 5.21 L12.83 2.51 L12.91 1.75 L13.29 0.84 L14.03 " +
            "0.35 L14.62 0.63 L15.1 1.32 L15.03 1.76 L14.75 3.61 L14.19 6.51 L13.82 8.46 L14.03 8.46 L14.28 8.21 L15.26 6.91 L16.91 " +
            "4.84 L17.64 4.02 L18.5 3.12 L19.04 2.69 L20.08 2.69 L20.84 3.82 L20.5 4.98 L19.43 6.33 L18.55 7.47 L17.29 9.17 L16.5 " +
            "10.53 L16.57 10.64 L16.76 10.62 L19.61 10.02 L21.16 9.74 L23 9.42 L23.83 9.81 L23.92 10.21 L23.59 11.01 L21.62 11.5 " +
            "L19.32 11.96 L15.88 12.77 L15.83 12.8 L15.88 12.86 L17.43 13.01 L18.09 13.05 L19.72 13.05 L22.74 13.27 L23.53 13.79 " +
            "L24 14.43 L23.92 14.92 L22.71 15.54 L21.07 15.15 L17.24 14.24 L15.93 13.91 L15.74 13.91 L15.74 14.02 L16.84 15.09 " +
            "L18.84 16.9 L21.35 19.23 L21.48 19.8 L21.16 20.26 L20.82 20.21 L18.61 18.55 L17.76 17.81 L15.83 16.19 L15.71 16.19 " +
            "L15.71 16.36 L16.15 17.01 L18.5 20.53 L18.62 21.61 L18.45 21.96 L17.84 22.17 L17.17 22.05 L15.8 20.13 L14.38 17.96 " +
            "L13.24 16.02 L13.1 16.1 L12.43 23.35 L12.11 23.72 L11.38 24 L10.77 23.54 L10.45 22.79 L10.77 21.32 L11.16 19.39 L11.48 " +
            "17.86 L11.76 15.96 L11.93 15.33 L11.92 15.29 L11.78 15.31 L10.35 17.27 L8.17 20.22 L6.44 22.06 L6.03 22.23 L5.31 21.86 " +
            "L5.38 21.2 L5.78 20.61 L8.17 17.57 L9.61 15.69 L10.54 14.6 L10.53 14.44 L10.47 14.44 L4.13 18.56 L3 18.71 L2.51 18.25 " +
            "L2.58 17.5 L2.81 17.26 L4.71 15.95 L4.71 15.96 Z";

        const string MusePath =
            "M5.91 3.87 C6.78 3.87 7.4 4.55 7.4 5.61 C7.4 6.67 7.23 7.63 6.94 9.66 C6.74 11.08 6.39 13.26 6.24 14.16 C6.52 13.63 " +
            "7.18 12.38 7.29 12.14 C8.67 9.37 10.1 6.9 10.51 6.25 C11.05 5.37 11.53 5.02 12.28 5.02 C12.66 5.02 13.12 5.22 13.35 " +
            "5.48 C13.66 5.83 13.73 6.4 13.71 7.02 C13.7 7.97 13.57 9.49 13.41 11.18 C13.33 11.93 13.19 13.47 13.09 14.5 C13.97 " +
            "12.92 15.59 10.03 16.25 9.03 C16.82 8.15 17.39 7.58 18.16 7.58 C18.83 7.58 19.65 8.05 19.6 9.3 C19.53 11.15 19.26 " +
            "15.17 19.14 16.98 C19.96 15.79 21.03 14.03 21.43 13.37 C21.84 12.7 22.26 12.16 22.89 12.14 C23.54 12.12 23.98 12.56 24 " +
            "13.24 C24.02 13.93 23.61 14.7 23.07 15.57 C22.49 16.51 21.83 17.52 21.03 18.47 C20.23 19.41 19.5 20.13 18.38 20.13 " +
            "C17.38 20.13 16.68 19.46 16.63 18.25 C16.6 17.61 16.72 16.23 16.81 15.16 C16.92 13.92 17.05 12.72 17.14 11.92 C16.26 " +
            "13.54 14.4 16.91 13.57 18.23 C12.75 19.52 12.36 19.98 11.49 19.98 C10.63 19.98 10.25 19.35 10.24 18.42 C10.23 17.41 " +
            "10.99 11.32 11.25 9.3 C10.83 10.19 9.8 12.39 9.16 13.69 C8.53 14.95 7.49 17.14 6.73 18.39 C6.18 19.3 5.57 19.98 4.66 " +
            "19.98 C3.75 19.98 3.24 19.36 3.24 18.38 C3.24 17.4 3.52 15.76 3.83 13.72 C3.98 12.74 4.15 11.67 4.35 10.53 C4.5 9.71 " +
            "4.75 8.26 4.9 7.37 C4.2 8.46 2.94 10.42 2.56 11.01 C2.13 11.67 1.75 12.15 1.12 12.15 C0.42 12.15 0 11.6 0 10.97 C0 " +
            "10.34 0.32 9.85 0.84 8.99 C1.52 7.88 2.73 6.38 3.39 5.58 C4.17 4.65 4.95 3.87 5.91 3.87 Z";

        const string GeminiPath =
            "M11.47 0.37 C11.65 -0.13 12.35 -0.12 12.52 0.38 L12.99 1.77 C13.7 3.84 14.86 5.72 16.38 7.28 C17.91 8.84 19.76 10.04 " +
            "21.81 10.79 L23.34 11.35 C23.82 11.52 23.83 12.22 23.34 12.4 L21.81 12.96 C19.82 13.7 18.01 14.86 16.51 16.36 C15.01 " +
            "17.87 13.86 19.69 13.13 21.69 L12.53 23.34 C12.35 23.83 11.67 23.83 11.49 23.34 L10.86 21.64 C10.13 19.65 8.98 17.85 " +
            "7.48 16.35 C5.99 14.85 4.2 13.7 2.22 12.97 L0.66 12.39 C0.18 12.21 0.17 11.52 0.66 11.34 L2.25 10.75 C4.22 10.01 6 " +
            "8.85 7.49 7.36 C8.97 5.86 10.12 4.06 10.84 2.07 L11.47 0.37 Z";

        const string OpenAIPath =
            "M13.8 23.98 C13.02 23.98 12.25 23.82 11.54 23.52 C10.83 23.22 10.18 22.79 9.64 22.25 C9.03 22.46 8.39 22.56 7.75 22.56 " +
            "C6.72 22.57 5.7 22.3 4.8 21.77 C3.91 21.25 3.15 20.5 2.62 19.61 C2.08 18.7 1.81 17.69 1.81 16.57 C1.81 16.1 1.87 15.6 " +
            "2 15.06 C1.38 14.48 0.87 13.79 0.52 13.02 C0.18 12.25 0 11.42 0 10.57 C0 9.71 0.18 8.88 0.55 8.08 C0.91 7.28 1.42 6.59 " +
            "2.07 6.02 C2.73 5.43 3.52 5.01 4.38 4.79 C4.54 3.9 4.92 3.07 5.47 2.35 C6.03 1.62 6.75 1.03 7.57 0.62 C8.38 0.21 9.29 " +
            "0 10.21 0 C11 0 11.75 0.15 12.47 0.46 C13.17 0.76 13.82 1.19 14.37 1.73 C14.97 1.52 15.61 1.41 16.25 1.42 C17.31 1.42 " +
            "18.29 1.68 19.2 2.21 C20.1 2.73 20.84 3.47 21.36 4.36 C21.92 5.27 22.2 6.29 22.2 7.41 C22.2 7.87 22.13 8.38 22.01 8.92 " +
            "C22.63 9.5 23.13 10.2 23.48 10.98 C23.83 11.75 24 12.55 24 13.4 C24.01 14.26 23.82 15.11 23.46 15.9 C23.09 16.7 22.58 " +
            "17.39 21.91 17.98 C21.26 18.56 20.47 18.97 19.63 19.18 C19.46 20.08 19.08 20.91 18.51 21.63 C17.96 22.35 17.25 22.94 " +
            "16.44 23.35 C15.62 23.77 14.72 23.98 13.8 23.98 M7.92 20.98 C8.72 20.98 9.41 20.81 9.99 20.48 L14.46 17.89 C14.62 " +
            "17.79 14.71 17.61 14.7 17.43 L14.7 15.37 L8.95 18.7 C8.63 18.91 8.22 18.91 7.9 18.7 L3.4 16.09 C3.4 16.14 3.39 16.2 " +
            "3.38 16.25 L3.38 16.54 C3.38 17.36 3.57 18.11 3.95 18.8 C4.34 19.46 4.91 20.01 5.59 20.38 C6.29 20.78 7.07 20.98 7.92 " +
            "20.98 M8.16 17.07 C8.24 17.11 8.33 17.14 8.42 17.14 C8.5 17.14 8.58 17.12 8.66 17.07 L10.44 16.04 L4.71 12.68 C4.36 " +
            "12.47 4.19 12.16 4.19 11.75 L4.19 6.54 C3.4 6.89 2.74 7.45 2.28 8.18 C1.81 8.88 1.56 9.72 1.57 10.57 C1.57 11.36 1.77 " +
            "12.11 2.16 12.83 C2.56 13.55 3.08 14.09 3.71 14.46 Z M13.8 22.39 C14.64 22.39 15.4 22.2 16.08 21.82 C16.75 21.44 17.31 " +
            "20.9 17.7 20.23 C18.1 19.56 18.29 18.81 18.29 17.98 L18.29 12.8 C18.3 12.62 18.21 12.46 18.06 12.37 L16.25 11.32 " +
            "L16.25 18 C16.25 18.42 16.07 18.73 15.72 18.94 L11.23 21.55 C11.97 22.1 12.87 22.4 13.8 22.39 M14.7 13.62 L14.7 10.36 " +
            "L12.01 8.82 L9.3 10.36 L9.3 13.62 L12.01 15.15 Z M7.76 5.97 C7.76 5.55 7.93 5.24 8.28 5.04 L12.78 2.42 C12.03 1.87 " +
            "11.13 1.58 10.21 1.58 C9.37 1.58 8.6 1.77 7.92 2.16 C7.25 2.53 6.69 3.08 6.3 3.74 C5.92 4.41 5.73 5.16 5.73 5.99 L5.73 " +
            "11.15 C5.73 11.34 5.81 11.49 5.97 11.6 L7.76 12.66 Z M19.84 17.43 C20.62 17.09 21.27 16.52 21.72 15.8 C22.19 15.09 " +
            "22.44 14.25 22.43 13.4 C22.43 12.62 22.23 11.87 21.84 11.15 C21.44 10.43 20.93 9.89 20.29 9.52 L15.84 6.93 C15.75 6.87 " +
            "15.66 6.84 15.58 6.86 C15.5 6.86 15.42 6.88 15.34 6.93 L13.56 7.94 L19.32 11.32 C19.48 11.4 19.61 11.54 19.7 11.7 " +
            "C19.79 11.84 19.84 12.02 19.84 12.23 Z M15.06 5.25 C15.41 5.03 15.76 5.03 16.11 5.25 L20.63 7.91 L20.63 7.48 C20.63 " +
            "6.71 20.44 5.99 20.06 5.3 C19.69 4.6 19.14 4.02 18.46 3.62 C17.78 3.2 16.98 3 16.08 3 C15.29 3 14.6 3.16 14.01 3.5 " +
            "L9.54 6.09 C9.39 6.19 9.3 6.36 9.3 6.54 L9.3 8.61 Z";
    }
}
