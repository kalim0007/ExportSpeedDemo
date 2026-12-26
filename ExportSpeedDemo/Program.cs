using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ExportSpeedDemo
{
    internal static class Program
    {
        /// <summary>
        /// No arguments: opens the window.
        /// "--run 2000 results.txt": runs without a window and writes the outcome to a file.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == "--run")
                return RunWithoutWindow(args[1], args[2]);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static int RunWithoutWindow(string countText, string file)
        {
            try
            {
                int count = int.Parse(countText, CultureInfo.InvariantCulture);
                var nothing = new Progress<int>();
                DemoOutcome outcome = new DemoRunner(Settings.ConnectionString)
                    .Run(count, _ => { }, nothing, nothing, _ => { }, CancellationToken.None);
                File.WriteAllText(file, OutcomeText.Describe(outcome));
                return outcome.SameData ? 0 : 1;
            }
            catch (Exception error)
            {
                File.WriteAllText(file, "FAILED" + Environment.NewLine + error);
                return 2;
            }
        }
    }
}
