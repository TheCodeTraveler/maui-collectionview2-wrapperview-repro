namespace MauiCv2Repro.WinUI;

public partial class App : MauiWinUIApplication
{
	public App()
	{
		InitializeComponent();
		Recorder.InstallUnhandledExceptionHook();
	}

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
