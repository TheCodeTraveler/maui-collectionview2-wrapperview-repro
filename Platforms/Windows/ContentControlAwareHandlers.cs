using Microsoft.Maui.Handlers;

namespace MauiCv2Repro.WinUI;

// Recommended fix 1, from user code: treat a ContentControl host like the Panel that SetupContainer and RemoveContainer already handle.
public class ContentControlAwareLabelHandler : LabelHandler
{
	protected override void SetupContainer()
	{
		if (ContainerView is not null || PlatformView.Parent is not Microsoft.UI.Xaml.Controls.ContentControl host)
		{
			base.SetupContainer();
			return;
		}

		host.Content = null;
		base.SetupContainer();
		host.Content = ContainerView;
	}

	protected override void RemoveContainer()
	{
		if (ContainerView?.Parent is not Microsoft.UI.Xaml.Controls.ContentControl host)
		{
			base.RemoveContainer();
			return;
		}

		host.Content = null;
		base.RemoveContainer();
		host.Content = PlatformView;
	}
}

public class ContentControlAwareImageHandler : ImageHandler
{
	protected override void SetupContainer()
	{
		if (ContainerView is not null || PlatformView.Parent is not Microsoft.UI.Xaml.Controls.ContentControl host)
		{
			base.SetupContainer();
			return;
		}

		host.Content = null;
		base.SetupContainer();
		host.Content = ContainerView;
	}

	protected override void RemoveContainer()
	{
		if (ContainerView?.Parent is not Microsoft.UI.Xaml.Controls.ContentControl host)
		{
			base.RemoveContainer();
			return;
		}

		host.Content = null;
		base.RemoveContainer();
		host.Content = PlatformView;
	}
}
