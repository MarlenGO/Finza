namespace Finza;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Одна копия приложения
        using var mutex = new Mutex(true, "Finza.SingleInstance", out bool first);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Finza.Show");
        if (!first)
        {
            showEvent.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        // Кодировка 1251 для старых текстов
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        Db.Init();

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
