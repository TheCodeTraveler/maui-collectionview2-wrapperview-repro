using Microsoft.Maui.Controls;
using Microsoft.UI.Xaml;

namespace MauiCv2Repro;

public class ScenarioPage : ContentPage
{
	static readonly string[] items = ["item"];
	static readonly byte[] onePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

	readonly TaskCompletionSource rootLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
	VisualElement? root;
	CollectionView? collectionView;

	public ScenarioPage()
	{
		Loaded += async (_, _) =>
		{
			Recorder.WriteStartedMarker();
			try
			{
				var (outcomeWhenNoException, detail) = await RunScenarioAsync(Recorder.ScenarioId);
				Recorder.Finish(collectionView?.Handler?.GetType().Name ?? "none", outcomeWhenNoException, detail);
			}
			catch (Exception exception)
			{
				Recorder.Record("RunScenarioAsync", exception);
				Recorder.Finish(collectionView?.Handler?.GetType().Name ?? "none", "clean", "scenario setup threw");
			}
		};
	}

	async Task<(string Outcome, string Detail)> RunScenarioAsync(string scenario)
	{
		switch (scenario)
		{
			case "s1-label-background-after-load":
				ShowItems(() => new Label { Text = "item" });
				await WaitUntilLoadedAsync();
				Act("set Label.BackgroundColor", () => ((Label)root!).BackgroundColor = Colors.Red);
				break;

			case "s2-label-background-removed":
				ShowItems(() => new Label { Text = "item", BackgroundColor = Colors.Red });
				await WaitUntilLoadedAsync();
				Act("clear Label.BackgroundColor", () => ((Label)root!).BackgroundColor = null);
				break;

			case "s3-label-selected-state-background":
				ShowItems(() =>
				{
					var label = new Label { Text = "item" };
					var selected = new VisualState { Name = "Selected" };
					selected.Setters.Add(new Setter { Property = VisualElement.BackgroundColorProperty, Value = Colors.Red });
					var group = new VisualStateGroup { Name = "CommonStates" };
					group.States.Add(new VisualState { Name = "Normal" });
					group.States.Add(selected);
					VisualStateManager.SetVisualStateGroups(label, [group]);
					return label;
				});
				collectionView!.SelectionMode = SelectionMode.Single;
				await WaitUntilLoadedAsync();
				Act("set CollectionView.SelectedItem", () => collectionView.SelectedItem = items[0]);
				break;

			case "s4-label-shadow-after-load":
				ShowItems(() => new Label { Text = "item" });
				await WaitUntilLoadedAsync();
				Act("set Label.Shadow", () => ((Label)root!).Shadow = new Shadow { Brush = new SolidColorBrush(Colors.Black), Offset = new Point(4, 4), Radius = 4, Opacity = 0.5f });
				break;

			case "s5-image-aspectfill-in-template":
				ShowItems(() => new Image { Source = ImageSource.FromStream(() => new MemoryStream(onePixelPng)), Aspect = Aspect.AspectFill, WidthRequest = 100, HeightRequest = 100 });
				await WaitUntilLoadedAsync();
				break;

			case "s6-label-header-background-after-load":
				var header = new Label { Text = "header" };
				root = header;
				header.Loaded += (_, _) => rootLoaded.TrySetResult();
				Content = collectionView = new CollectionView { ItemsSource = items, Header = header, ItemTemplate = new DataTemplate(() => new Grid { Children = { new Label { Text = "item" } } }) };
				await WaitUntilLoadedAsync();
				Act("set header Label.BackgroundColor", () => header.BackgroundColor = Colors.Red);
				break;

			case "c1-grid-wrapped-label-background-after-load":
				Label? wrapped = null;
				ShowItems(() => new Grid { Children = { wrapped = new Label { Text = "item" } } });
				await WaitUntilLoadedAsync();
				Act("set wrapped Label.BackgroundColor", () => wrapped!.BackgroundColor = Colors.Red);
				break;

			default:
				throw new InvalidOperationException($"Unknown scenario '{scenario}'. Set REPRO_SCENARIO.");
		}

		await Task.Delay(1500);
		return DescribeVisibility();
	}

	void ShowItems(Func<VisualElement> createItemRoot)
	{
		Content = collectionView = new CollectionView
		{
			ItemsSource = items,
			ItemTemplate = new DataTemplate(() =>
			{
				var itemRoot = createItemRoot();
				root = itemRoot;
				itemRoot.Loaded += (_, _) => rootLoaded.TrySetResult();
				return itemRoot;
			})
		};
	}

	async Task WaitUntilLoadedAsync()
	{
		await Task.WhenAny(rootLoaded.Task, Task.Delay(TimeSpan.FromSeconds(10)));
		if (!rootLoaded.Task.IsCompleted)
		{
			throw new TimeoutException("The item root never loaded.");
		}

		await Task.Delay(500);
	}

	static void Act(string where, Action action)
	{
		try
		{
			action();
		}
		catch (Exception exception)
		{
			Recorder.Record(where, exception);
		}
	}

	// A view whose platform element is no longer in the visual tree is the blank item the bug leaves behind.
	(string Outcome, string Detail) DescribeVisibility()
	{
		var platformView = (root as IView)?.Handler?.PlatformView as FrameworkElement;
		if (platformView is null)
		{
			return ("clean", "root has no platform view to inspect");
		}

		var visible = platformView.IsLoaded && platformView.Parent is not null;
		return (visible ? "clean" : "blank", $"platform view {platformView.GetType().Name} IsLoaded={platformView.IsLoaded} Parent={platformView.Parent?.GetType().Name ?? "null"}");
	}
}
