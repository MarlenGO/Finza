namespace Finza;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Собрать значок приложения
        if (args.Length == 2 && args[0] == "--make-icon")
        {
            Logo.SaveIco(args[1]);
            return;
        }

        // Одна копия приложения
        using var mutex = new Mutex(true, "Finza.SingleInstance", out bool first);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Finza.Show");
        if (!first && args.Contains("--restart"))
        {
            // Перезапуск: ждём выхода старой копии
            try { first = mutex.WaitOne(10000); }
            catch (AbandonedMutexException) { first = true; }
        }
        if (!first)
        {
            showEvent.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        // Кодировка 1251 для старых текстов
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        Db.Init();
        ToolStripManager.Renderer = new MenuRenderer();

        var form = new MainForm();
        var waiter = new Thread(() =>
        {
            while (showEvent.WaitOne())
                form.BeginInvoke(form.ShowFromTray);
        });
        waiter.IsBackground = true;
        waiter.Start();

        Application.Run(form);
    }
}
