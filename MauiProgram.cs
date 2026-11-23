using Microsoft.Maui.Hosting;

namespace MauiCv2Repro;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
		=> MauiApp.CreateBuilder().UseMauiApp<ReproApp>().Build();
}

public class ReproApp : Microsoft.Maui.Controls.Application
{
	protected override Microsoft.Maui.Controls.Window CreateWindow(Microsoft.Maui.IActivationState? activationState)
		=> new(new ScenarioPage());
}
