using System.Text.Json;

namespace MauiCv2Repro;

public sealed record RecordedException(string Where, string Type, string HResult, string Message, string Stack);

public static class Recorder
{
	public const string ComExceptionHResult = "0x800F1000";

	static readonly List<RecordedException> exceptions = [];
	static readonly List<string> firstChanceStacks = [];
	[ThreadStatic] static bool isRecordingFirstChance;

	public static string Trigger { get; set; } = "";

	public static string ScenarioId => Environment.GetEnvironmentVariable("REPRO_SCENARIO") ?? "";
	public static string OutputDirectory => Environment.GetEnvironmentVariable("REPRO_OUT_DIR") ?? Path.Combine(AppContext.BaseDirectory, "results");

	public static void WriteStartedMarker()
	{
		Directory.CreateDirectory(OutputDirectory);
		File.WriteAllText(Path.Combine(OutputDirectory, $"{ScenarioId}.started"), DateTime.UtcNow.ToString("O"));
	}

	// An exception thrown from a dispatcher callback (Loaded, VisualStateManager) would otherwise fail-fast the process.
	public static void InstallUnhandledExceptionHook()
	{
		Microsoft.UI.Xaml.Application.Current.UnhandledException += (_, e) =>
		{
			Record("UnhandledException", e.Exception);
			e.Handled = true;
		};

		// The stack of an exception that reaches UnhandledException has already unwound, and e.Exception.ToString() holds only the throwing frame, so append the callers.
		AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
		{
			if (isRecordingFirstChance || e.Exception.HResult != unchecked((int)0x800F1000))
			{
				return;
			}

			isRecordingFirstChance = true;
			try
			{
				lock (firstChanceStacks)
				{
					firstChanceStacks.Add(e.Exception.ToString() + Environment.NewLine + Environment.StackTrace);
				}
			}
			finally
			{
				isRecordingFirstChance = false;
			}
		};
	}

	public static void Record(string where, Exception exception)
	{
		lock (exceptions)
		{
			exceptions.Add(new RecordedException(where, exception.GetType().FullName ?? "", $"0x{(uint)exception.HResult:X8}", exception.Message, exception.ToString()));
		}
	}

	public static void Finish(string handlerType, string subjectHandlerType, string outcomeWhenNoException, string detail)
	{
		RecordedException[] recorded;
		lock (exceptions)
		{
			recorded = [.. exceptions];
		}

		var outcome = recorded.Any(e => e.HResult.Equals(ComExceptionHResult, StringComparison.OrdinalIgnoreCase))
			? "com-exception-0x800F1000"
			: recorded.Length > 0 ? "other-exception" : outcomeWhenNoException;

		string[] firstChance;
		lock (firstChanceStacks)
		{
			firstChance = [.. firstChanceStacks];
		}

		Directory.CreateDirectory(OutputDirectory);
		var result = new { scenario = ScenarioId, handler = handlerType, subjectHandler = subjectHandlerType, outcome, detail, trigger = Trigger, exceptions = recorded, firstChanceStacks = firstChance };
		File.WriteAllText(Path.Combine(OutputDirectory, $"{ScenarioId}.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
		Console.WriteLine($"REPRO-RESULT scenario={ScenarioId} handler={handlerType} outcome={outcome}");
		Console.Out.Flush();
		Environment.Exit(0);
	}
}
