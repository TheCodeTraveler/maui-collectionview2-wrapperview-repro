namespace MauiCv2Repro;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder().UseMauiApp<ReproApp>();
#if WINDOWS
		if (Environment.GetEnvironmentVariable("REPRO_FIX") == "1")
		{
			builder.ConfigureMauiHandlers(handlers =>
			{
				handlers.AddHandler<Label, WinUI.ContentControlAwareLabelHandler>();
				handlers.AddHandler<Image, WinUI.ContentControlAwareImageHandler>();
			});
		}
#endif
		return builder.Build();
	}
}

public class ReproApp : Microsoft.Maui.Controls.Application
{
	protected override Microsoft.Maui.Controls.Window CreateWindow(Microsoft.Maui.IActivationState? activationState)
		=> new(new ScenarioPage());
}
