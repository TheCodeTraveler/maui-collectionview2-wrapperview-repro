

namespace MauiCv2Repro;

public class ScenarioPage : ContentPage
{
	static readonly string[] items = ["item"];
	static readonly byte[] onePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

	readonly TaskCompletionSource rootLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
	VisualElement? subject;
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

	enum Expectation { WrapperAfterAct, WrapperThenRemoved, VisibleOnly }

	async Task<(string Outcome, string Detail)> RunScenarioAsync(string scenario)
	{
		Expectation expectation = Expectation.WrapperAfterAct;
		Color? backgroundToVerify = null;
		var removedWrapperBeforeClear = true;

		switch (scenario)
		{
			case "s1-label-background-after-load":
				ShowItems(() => ItemOf(new Label { Text = "item" }));
				await WaitUntilLoadedAsync();
				Act("set Label.BackgroundColor", () => ((Label)subject!).BackgroundColor = Colors.Red);
				break;

			case "s2-label-background-removed":
				expectation = Expectation.WrapperThenRemoved;
				ShowItems(() => ItemOf(new Label { Text = "item", BackgroundColor = Colors.Red }));
				await WaitUntilLoadedAsync();
				removedWrapperBeforeClear = ContainerOf(subject) is Microsoft.Maui.Platform.WrapperView;
				Act("clear Label.BackgroundColor", () => ((Label)subject!).BackgroundColor = null);
				break;

			case "s3-label-selected-state-background":
				backgroundToVerify = Colors.Red;
				ShowItems(() =>
				{
					var label = new Label { Text = "item" };
					var selected = new VisualState { Name = "Selected" };
					selected.Setters.Add(new Setter { Property = VisualElement.BackgroundColorProperty, Value = Colors.Red });
					var group = new VisualStateGroup { Name = "CommonStates" };
					group.States.Add(new VisualState { Name = "Normal" });
					group.States.Add(selected);
					VisualStateManager.SetVisualStateGroups(label, [group]);
					return ItemOf(label);
				});
				collectionView!.SelectionMode = SelectionMode.Single;
				await WaitUntilLoadedAsync();
				Act("set CollectionView.SelectedItem", () => collectionView.SelectedItem = items[0]);
				break;

			case "s4-label-shadow-after-load":
				ShowItems(() => ItemOf(new Label { Text = "item" }));
				await WaitUntilLoadedAsync();
				Act("set Label.Shadow", () => ((Label)subject!).Shadow = new Shadow { Brush = new SolidColorBrush(Colors.Black), Offset = new Point(4, 4), Radius = 4, Opacity = 0.5f });
				break;

			case "s5-image-aspectfill-after-load":
				ShowItems(() => ItemOf(new Image { Source = ImageSource.FromStream(() => new MemoryStream(onePixelPng)), WidthRequest = 100, HeightRequest = 100 }));
				await WaitUntilLoadedAsync();
				Act("set Image.Aspect to AspectFill", () => ((Image)subject!).Aspect = Aspect.AspectFill);
				break;

			case "s6-label-header-background-after-load":
				var header = new Label { Text = "header" };
				header.Loaded += (sender, _) => SubjectLoaded((VisualElement)sender!);
				Content = collectionView = new CollectionView { ItemsSource = items, Header = header, ItemTemplate = new DataTemplate(() => new Grid { Children = { new Label { Text = "item" } } }) };
				await WaitUntilLoadedAsync();
				Act("set header Label.BackgroundColor", () => ((Label)subject!).BackgroundColor = Colors.Red);
				break;

			case "s7-label-clip-after-load":
				ShowItems(() => ItemOf(new Label { Text = "item" }));
				await WaitUntilLoadedAsync();
				Act("set Label.Clip", () => ((Label)subject!).Clip = new Microsoft.Maui.Controls.Shapes.RectangleGeometry(new Rect(0, 0, 50, 20)));
				break;

			case "c1-grid-wrapped-label-background-after-load":
				ShowItems(() =>
				{
					var wrapped = new Label { Text = "item" };
					return (new Grid { Children = { wrapped } }, wrapped);
				});
				await WaitUntilLoadedAsync();
				Act("set wrapped Label.BackgroundColor", () => ((Label)subject!).BackgroundColor = Colors.Red);
				break;

			case "c2-image-aspectfill-in-template":
				expectation = Expectation.VisibleOnly;
				ShowItems(() => ItemOf(new Image { Source = ImageSource.FromStream(() => new MemoryStream(onePixelPng)), Aspect = Aspect.AspectFill, WidthRequest = 100, HeightRequest = 100 }));
				await WaitUntilLoadedAsync();
				break;

			default:
				throw new InvalidOperationException($"Unknown scenario '{scenario}'. Set REPRO_SCENARIO.");
		}

		await Task.Delay(1500);
		return Describe(expectation, backgroundToVerify, removedWrapperBeforeClear);
	}

	static (VisualElement Root, VisualElement Subject) ItemOf(VisualElement itemRoot) => (itemRoot, itemRoot);

	void ShowItems(Func<(VisualElement Root, VisualElement Subject)> createItem)
	{
		Content = collectionView = new CollectionView
		{
			ItemsSource = items,
			ItemTemplate = new DataTemplate(() =>
			{
				var (itemRoot, itemSubject) = createItem();
				itemSubject.Loaded += (sender, _) => SubjectLoaded((VisualElement)sender!);
				return itemRoot;
			})
		};
	}

	void SubjectLoaded(VisualElement loadedSubject)
	{
		subject = loadedSubject;
		rootLoaded.TrySetResult();
	}

	async Task WaitUntilLoadedAsync()
	{
		await Task.WhenAny(rootLoaded.Task, Task.Delay(TimeSpan.FromSeconds(10)));
		if (!rootLoaded.Task.IsCompleted)
		{
			throw new TimeoutException("The item never loaded.");
		}

		await Task.Delay(500);
	}

	static void Act(string where, Action action)
	{
		Recorder.Trigger = where;
		try
		{
			action();
		}
		catch (Exception exception)
		{
			Recorder.Record(where, exception);
		}
	}

	static Microsoft.UI.Xaml.FrameworkElement? ContainerOf(VisualElement? view)
		=> (view?.Handler as IPlatformViewHandler)?.ContainerView;

	// A trigger that did not run must not look like a clean pass, so each check reports trigger-not-applied.
	(string Outcome, string Detail) Describe(Expectation expectation, Color? backgroundToVerify, bool hadWrapperBeforeClear)
	{
		var platformView = (subject?.Handler as IPlatformViewHandler)?.PlatformView;
		if (platformView is null)
		{
			return ("trigger-not-applied", "the subject has no platform view to inspect");
		}

		var container = ContainerOf(subject);
		var detail = $"platform view {platformView.GetType().Name} IsLoaded={platformView.IsLoaded} Parent={platformView.Parent?.GetType().Name ?? "null"} Container={container?.GetType().Name ?? "null"}";

		switch (expectation)
		{
			case Expectation.WrapperAfterAct:
				if (container is not Microsoft.Maui.Platform.WrapperView || !ReferenceEquals(platformView.Parent, container) || !platformView.IsLoaded)
				{
					return ("trigger-not-applied", $"expected a loaded WrapperView parent after the trigger: {detail}");
				}

				if (backgroundToVerify is not null && subject?.BackgroundColor != backgroundToVerify)
				{
					return ("trigger-not-applied", $"the selected state never applied the background: {detail}");
				}

				return ("clean", detail);

			case Expectation.WrapperThenRemoved:
				if (!hadWrapperBeforeClear || container is not null)
				{
					return ("trigger-not-applied", $"expected a WrapperView before the clear and none after (hadWrapperBeforeClear={hadWrapperBeforeClear}): {detail}");
				}

				return (platformView.IsLoaded && platformView.Parent is not null ? "clean" : "blank", detail);

			default:
				return (platformView.IsLoaded && platformView.Parent is not null ? "clean" : "blank", detail);
		}
	}
}
