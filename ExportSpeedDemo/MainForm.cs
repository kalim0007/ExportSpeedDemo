using System;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ExportSpeedDemo
{
    public sealed class MainForm : Form
    {
        private readonly TextBox _server = new TextBox { Width = 320 };
        private readonly TextBox _user = new TextBox { Width = 200 };
        private readonly TextBox _password = new TextBox { Width = 200, UseSystemPasswordChar = true };
        private readonly NumericUpDown _count = new NumericUpDown
        {
            Minimum = 100, Maximum = 20000, Increment = 500, Value = 2000, ThousandsSeparator = true, Width = 100
        };
        private readonly Button _run = new Button { Text = "Run demo", AutoSize = true, Padding = new Padding(12, 4, 12, 4) };
        private readonly Button _cancelButton = new Button { Text = "Cancel", AutoSize = true, Padding = new Padding(8, 4, 8, 4), Enabled = false };
        private readonly TimeBar _slowBar = new TimeBar("Before: one row at a time", Color.FromArgb(219, 72, 44)) { Dock = DockStyle.Fill };
        private readonly TimeBar _fastBar = new TimeBar("After: parallel batches and bulk insert", Color.FromArgb(15, 123, 85)) { Dock = DockStyle.Fill };
        private readonly Label _headline = new Label { AutoSize = true, Text = " ", Margin = new Padding(0, 8, 0, 4) };
        private readonly TextBox _log = new TextBox
        {
            Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = Color.White
        };
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 100 };

        private readonly Stopwatch _watch = new Stopwatch();
        private CancellationTokenSource _cancel;
        private bool _slowRunning;
        private double _slowSeconds;
        private int _slowPercent;
        private int _fastPercent;

        public MainForm()
        {
            Text = "Export Speed Demo";
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.White;
            ClientSize = new Size(820, 730);
            MinimumSize = new Size(680, 700);
            StartPosition = FormStartPosition.CenterScreen;
            var saved = new SqlConnectionStringBuilder(Settings.ConnectionString);
            _server.Text = saved.DataSource;
            _user.Text = saved.UserID;
            _password.Text = saved.Password;
            _headline.Font = new Font(Font.FontFamily, 15F, FontStyle.Bold);

            BuildLayout();

            _run.Click += async (s, e) => await RunDemo();
            _cancelButton.Click += (s, e) => { _cancelButton.Enabled = false; _cancel.Cancel(); };
            _timer.Tick += (s, e) => ShowBars();
            FormClosing += (s, e) => { if (_cancel != null) _cancel.Cancel(); };
            AcceptButton = _run;
        }

        private void BuildLayout()
        {
            var purpose = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 14),
                Text = "Shows the kind of problem I fixed at work: converting old production results into reporting " +
                       "tables took far too long. This is new code with invented data, written only to show the method."
            };

            var options = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            options.Controls.Add(Caption("SQL Server"), 0, 0);
            options.Controls.Add(_server, 1, 0);
            options.Controls.Add(Caption("User (empty = Windows login)"), 0, 1);
            options.Controls.Add(_user, 1, 1);
            options.Controls.Add(Caption("Password"), 0, 2);
            options.Controls.Add(_password, 1, 2);
            options.Controls.Add(Caption("Results to export"), 0, 3);
            options.Controls.Add(_count, 1, 3);

            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 14) };
            buttons.Controls.Add(_run);
            buttons.Controls.Add(_cancelButton);

            var page = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 1 };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (Control row in new Control[] { purpose, options, buttons })
            {
                page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                page.Controls.Add(row);
            }
            foreach (Control bar in new Control[] { _slowBar, _fastBar })
            {
                page.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
                page.Controls.Add(bar);
            }
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(new Label
            {
                Text = "The length of a bar is the time it took. Shorter is faster.",
                AutoSize = true, ForeColor = Color.FromArgb(80, 90, 100)
            });
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(_headline);
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(_log);
            Controls.Add(page);

            // Lets the long text wrap when the window gets narrower.
            page.SizeChanged += (s, e) => purpose.MaximumSize = new Size(Math.Max(200, page.ClientSize.Width - 44), 0);
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 12, 4) };
        }

        private async Task RunDemo()
        {
            int count = (int)_count.Value;
            string connection = ConnectionString();
            SetRunning(true);

            using (_cancel = new CancellationTokenSource())
            {
                CancellationToken cancel = _cancel.Token;
                var log = new Progress<string>(line =>
                {
                    _log.AppendText(line + Environment.NewLine);
                    if (line.StartsWith("Before") || line.StartsWith("After"))
                        _watch.Restart();
                    if (line.StartsWith("Before"))
                        _slowRunning = true;
                });
                var slow = new Progress<int>(done => _slowPercent = Percent(done, count, _slowPercent));
                var fast = new Progress<int>(done => _fastPercent = Percent(done, count, _fastPercent));
                var slowFinished = new Progress<double>(seconds => { _slowSeconds = seconds; _slowRunning = false; _watch.Reset(); });

                try
                {
                    DemoOutcome outcome = await Task.Run(() => new DemoRunner(connection).Run(count,
                        ((IProgress<string>)log).Report, slow, fast, ((IProgress<double>)slowFinished).Report, cancel));
                    ShowOutcome(outcome);
                }
                catch (OperationCanceledException)
                {
                    _log.AppendText("Cancelled." + Environment.NewLine);
                }
                catch (SqlException error)
                {
                    _log.AppendText("SQL Server error: " + error.Message + Environment.NewLine +
                                    "Check the server name and login. Examples of a server name: localhost, .\\SQLEXPRESS, (localdb)\\MSSQLLocalDB" +
                                    Environment.NewLine);
                }
                catch (Exception error)
                {
                    _log.AppendText("Error: " + error.Message + Environment.NewLine);
                }
            }

            _cancel = null;
            SetRunning(false);
        }

        private string ConnectionString()
        {
            var builder = new SqlConnectionStringBuilder { DataSource = _server.Text.Trim() };
            if (_user.Text.Trim().Length == 0)
            {
                builder.IntegratedSecurity = true;
            }
            else
            {
                builder.UserID = _user.Text.Trim();
                builder.Password = _password.Text;
            }
            return builder.ConnectionString;
        }

        private static int Percent(int done, int count, int current)
        {
            // Parallel batches can report out of order, so never go back.
            return Math.Max(current, (int)(100L * done / count));
        }

        private void SetRunning(bool running)
        {
            if (IsDisposed)
                return;
            _run.Enabled = _server.Enabled = _user.Enabled = _password.Enabled = _count.Enabled = !running;
            _cancelButton.Enabled = running;
            _timer.Enabled = running;
            _watch.Reset();
            _slowRunning = false;
            if (running)
            {
                _slowSeconds = 0;
                _slowPercent = _fastPercent = 0;
                _headline.Text = " ";
                _log.Clear();
                ShowBars();
            }
        }

        private void ShowBars()
        {
            double now = _watch.Elapsed.TotalSeconds;
            if (_slowRunning)
                _slowBar.Show(now, now / Math.Max(0.01, _slowPercent / 100.0), _slowPercent);
            else
                _slowBar.Show(_slowSeconds, _slowSeconds, _slowSeconds > 0 ? 100 : 0);

            bool fastRunning = !_slowRunning && _slowSeconds > 0 && _watch.IsRunning;
            _fastBar.Show(fastRunning ? now : 0, _slowSeconds, fastRunning ? _fastPercent : 0);
        }

        public void ShowOutcome(DemoOutcome outcome)
        {
            _timer.Stop();
            _slowBar.Show(outcome.SlowSeconds, Math.Max(outcome.SlowSeconds, outcome.FastSeconds), 100);
            _fastBar.Show(outcome.FastSeconds, Math.Max(outcome.SlowSeconds, outcome.FastSeconds), 100);
            _headline.Text = outcome.SameData
                ? outcome.TimesFaster.ToString("0.0", CultureInfo.InvariantCulture) + " times faster, with exactly the same data"
                : "The two outputs are different";
            _headline.ForeColor = outcome.SameData ? Color.FromArgb(15, 123, 85) : Color.FromArgb(180, 30, 20);
            _log.AppendText(Environment.NewLine + OutcomeText.Describe(outcome) + Environment.NewLine);
        }
    }
}
