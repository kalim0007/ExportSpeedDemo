using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace ExportSpeedDemo
{
    /// <summary>A labelled bar whose length shows the time taken.</summary>
    public sealed class TimeBar : Control
    {
        private readonly Color _color;
        private double _seconds;
        private double _scaleSeconds = 1;
        private int _percent;

        public TimeBar(string title, Color color)
        {
            Text = title;
            _color = color;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Height = 74;
        }

        public void Show(double seconds, double scaleSeconds, int percent)
        {
            _seconds = seconds;
            _scaleSeconds = Math.Max(scaleSeconds, 0.001);
            _percent = percent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            const int barHeight = 34;
            int labelSpace = LogicalWidth(130);
            int fullWidth = Math.Max(10, Width - labelSpace);

            using (var bold = new Font(Font, FontStyle.Bold))
            using (var text = new SolidBrush(ForeColor))
            using (var empty = new SolidBrush(Color.FromArgb(232, 236, 240)))
            using (var fill = new SolidBrush(_color))
            {
                string progress = _percent >= 100 ? "   (finished)" : _percent > 0 ? "   " + _percent + "%" : "";
                e.Graphics.DrawString(Text + progress, bold, text, 0, 0);

                int top = Font.Height + 8;
                e.Graphics.FillRectangle(empty, 0, top, fullWidth, barHeight);
                int width = (int)(fullWidth * Math.Min(1.0, _seconds / _scaleSeconds));
                if (_seconds > 0)
                    e.Graphics.FillRectangle(fill, 0, top, Math.Max(3, width), barHeight);

                string time = _seconds > 0 ? _seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s" : "-";
                e.Graphics.DrawString(time, bold, text, fullWidth + 12, top + (barHeight - Font.Height) / 2);
            }
        }

        private int LogicalWidth(int pixels)
        {
            return Math.Min(pixels, Width / 3);
        }
    }
}
