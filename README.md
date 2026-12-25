# `CameraView.IsBusy` is always `false`

Repro for .NET MAUI Community Toolkit `CommunityToolkit.Maui.Camera` 9.0.0.

`CameraView.IsBusy` never changes: no code in the package sets it, on any platform.

## Run it

You need the .NET 11 SDK. You don't need a camera, a device or a .NET MAUI workload.

```bash
dotnet run -- IsBusy
```

The program reads the released assembly of every platform from the NuGet package with [Mono.Cecil](https://github.com/jbevain/cecil). It lists the methods that call the internal `IsBusy` setter or use its private `BindablePropertyKey`, which are the two ways to set this read-only property.

## Expected

At least one method on each device platform sets `IsBusy`, so the program exits with code 0.

## Actual

No method sets it, and the program exits with code 1:

```text
net11.0-android37.0: 0 method(s) set CameraView.IsBusy
net11.0-ios27.2: 0 method(s) set CameraView.IsBusy
net11.0-maccatalyst27.2: 0 method(s) set CameraView.IsBusy
net11.0-windows10.0.19041: 0 method(s) set CameraView.IsBusy
net11.0: 0 method(s) set CameraView.IsBusy
RESULT: IsBusy is set on 0 of 4 device platforms
```

## Control

The same check on `IsAvailable`, the other read-only property of this kind, finds its caller on every device platform (exit code 0):

```bash
dotnet run -- IsAvailable
```

```text
net11.0-android37.0: 1 method(s) set CameraView.IsAvailable
    CommunityToolkit.Maui.Extensions.CameraViewExtensions.UpdateAvailability
net11.0-ios27.2: 1 method(s) set CameraView.IsAvailable
    CommunityToolkit.Maui.Extensions.CameraViewExtensions.UpdateAvailability
net11.0-maccatalyst27.2: 1 method(s) set CameraView.IsAvailable
    CommunityToolkit.Maui.Extensions.CameraViewExtensions.UpdateAvailability
net11.0-windows10.0.19041: 1 method(s) set CameraView.IsAvailable
    CommunityToolkit.Maui.Extensions.CameraViewExtensions.UpdateAvailability
net11.0: 0 method(s) set CameraView.IsAvailable
RESULT: IsAvailable is set on 4 of 4 device platforms
```

The plain `net11.0` assembly has no camera code, so it doesn't count.

## See it on a device

This page compiles for Android against Camera 9.0.0 and .NET MAUI 11.0.20. We haven't run it on a device.

1. Create an app with `dotnet new maui -n CameraBusyCheck`.
2. Add the package `CommunityToolkit.Maui.Camera` 9.0.0 and set `Microsoft.Maui.Controls` to 11.0.20.
3. In `MauiProgram.cs`, add `using CommunityToolkit.Maui;` and call `.UseMauiCommunityToolkitCamera()` after `.UseMauiApp<App>()`.
4. Add the [camera permissions](https://learn.microsoft.com/dotnet/communitytoolkit/maui/views/camera-view) for your platform.
5. Add the page below and show it: in `App.xaml.cs`, return `new Window(new CameraBusyPage())`.
6. Press **Capture**.

Expected: `IsBusy during the capture: True`. With this bug: `IsBusy during the capture: False`.

```csharp
using CommunityToolkit.Maui.Views;

namespace CameraBusyCheck;

public class CameraBusyPage : ContentPage
{
	readonly CameraView cameraView = new();
	readonly Label resultLabel = new() { Text = "Press Capture" };

	public CameraBusyPage()
	{
		var captureButton = new Button { Text = "Capture" };
		captureButton.Clicked += OnCaptureButtonClicked;

		var layout = new Grid
		{
			RowDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)]
		};
		layout.Add(cameraView, 0, 0);
		layout.Add(resultLabel, 0, 1);
		layout.Add(captureButton, 0, 2);

		Content = layout;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();

		try
		{
			await Permissions.RequestAsync<Permissions.Camera>();
			await cameraView.StartCameraPreview(CancellationToken.None);
		}
		catch (Exception exception)
		{
			resultLabel.Text = exception.Message;
		}
	}

	async void OnCaptureButtonClicked(object? sender, EventArgs e)
	{
		try
		{
			using var captureTimeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			var captureTask = cameraView.CaptureImage(captureTimeoutSource.Token);
			var isBusyDuringTheCapture = cameraView.IsBusy;
			await using var photo = await captureTask;

			resultLabel.Text = $"IsAvailable: {cameraView.IsAvailable}, IsBusy during the capture: {isBusyDuringTheCapture}";
		}
		catch (Exception exception)
		{
			resultLabel.Text = exception.Message;
		}
	}
}
```

Issue: CommunityToolkit/Maui#3614 (https://github.com/CommunityToolkit/Maui/issues/3614)
