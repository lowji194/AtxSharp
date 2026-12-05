> **AtxSharp v2 Preview:** [New Core build, tests and API guide](docs/V2.md). The content below describes the legacy API; the bundled atx-agent is a nonfunctional placeholder.

# AtxSharp

[![Language: C#](https://img.shields.io/badge/language-C%23-512BD4)](AtxSharp.cs)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**Android UI automation in C#, with a familiar WebDriver-style interface.**

AtxSharp is a lightweight client for Android devices and emulators running atx-agent. It provides asynchronous element lookup, touch input, UI inspection and screenshots without requiring a separate Selenium server.

[Tiếng Việt](README-VI.md) · [Source](AtxSharp.cs) · [Issues](https://github.com/lowji194/AtxSharp/issues)

## Features

- Locate Android UI elements by resource ID, text, class name or XPath.
- Interact with elements and read their displayed text.
- Capture screenshots, inspect XML hierarchy and identify the foreground package.
- Perform tap, long press, swipe and Android navigation actions.
- Open deep links and support Unicode input through an installed ADB Keyboard.
- Connect to separate forwarded ports for independent devices or emulators.

## Requirements

- A C# project targeting a compatible .NET runtime (modern .NET recommended).
- Newtonsoft.Json.
- Android platform tools (ADB) and a reachable atx-agent instance on a device you control.
- USB debugging or an authorized emulator connection.

## Quick start

Add [AtxSharp.cs](AtxSharp.cs) to your project and install the JSON dependency:

```bash
dotnet add package Newtonsoft.Json
adb devices
adb -s emulator-5556 forward tcp:7913 tcp:7912
```

Use the appropriate serial number and an unused local port for your own device.

```csharp
using AtxSharp;

var driver = new AtxAgentDriver(7913, 60);
var button = await driver.FindElement(By.Text("Sign in"));
await button.Click();

var input = await driver.FindElement(By.Id("com.example:id/email"));
await input.SendKeys("test@example.com");

var labels = await driver.FindElements(By.XPath("//android.widget.TextView"));
foreach (var label in labels)
    Console.WriteLine(label.GetText());

await driver.TakeScreenshot("screen.png");
```

The sample uses illustrative element identifiers. Inspect the actual app hierarchy to obtain valid selectors.

## API reference

| Method | Purpose |
| --- | --- |
| AtxAgentDriver(port, timeout) | Connect to a forwarded local agent port |
| FindElement(By) / FindElements(By) | Locate one or multiple UI elements |
| By.Id / By.ClassName / By.Text / By.XPath | Create a selector |
| Click() / SendKeys(text) / GetText() | Interact with an element |
| GetPageSource() | Return the current UI hierarchy as XML |
| GetCurrentPackage() | Identify the foreground Android package |
| TakeScreenshot(path) / Screenshot() | Save an image or return its bytes |
| GetScreenSize() | Return the display width and height |
| OpenDeeplink(uri, pkg) | Open a deep link in the target package |
| Swipe(x1, y1, x2, y2, duration) | Swipe; default duration 0.2 seconds |
| Tap(x, y) / LongTap(x, y, duration) | Touch or hold a screen location |
| PressBack() / Home() / OpenRecentApps() | Android navigation |
| HumanSendKeyWithAdbKeyboard(text, delayMs, byChar) | Input text using a separately installed ADB Keyboard |

## Multiple devices

Assign each device a distinct local forwarded port and construct a separate driver instance. Keep device state and test data isolated. Coordinate-based interactions depend on display size; prefer element selectors when possible.

## Project layout

| Path | Contents |
| --- | --- |
| AtxSharp.cs | Client, selectors and element implementation |
| app/ | Android-related project resources |
| codemau/ | Example materials |
| README-VI.md | Vietnamese reference |

## Troubleshooting

- **Connection refused:** verify that the agent is running and the ADB forwarding rule points to the right device.
- **Element not found:** inspect GetPageSource(), wait for the UI to settle and verify the selector.
- **Incorrect text input:** check the active input method and Android version.
- **Unexpected gesture:** inspect the screen dimensions and orientation.

This is a source-distributed library, not a published NuGet package. Android and atx-agent compatibility depends on your test environment.

## Contributing

Open an issue with your Android version, agent version, .NET runtime, minimal C# reproduction and sanitized logs. Do not include personal device data.

## Detailed usage examples

### Finding elements and handling multiple results

`FindElement` supports ID, class name, text and XPath. **FindElements only supports XPath**; the other locator types are available for single-element lookup only.

The driver constructor accepts a timeout in seconds (default **30**). Selector-based lookup retries within the configured timeout. XPath lookup reads the hierarchy and may have different timing behavior. Use your application's actual resource IDs and selectors.

```csharp
var driver = new AtxAgentDriver(7913, 60);
var item = await driver.FindElement(By.ClassName("android.widget.TextView"));
Console.WriteLine(item.GetText());

var rows = await driver.FindElements(By.XPath("//android.widget.TextView"));
foreach (var row in rows)
    Console.WriteLine(row.GetText());
```

### Deep links and foreground application

```csharp
await driver.OpenDeeplink("app://product?id=123", "com.example.app");
Console.WriteLine(await driver.GetCurrentPackage());
Console.WriteLine(await driver.GetPageSource());
```

### Touch gestures and Android navigation

```csharp
await driver.Swipe(100, 500, 900, 500, 0.3);
await driver.Tap(200, 400);
await driver.LongTap(300, 800, 1.5);
await driver.PressBack();
await driver.OpenRecentApps();
await driver.Home();
```

Gesture coordinates are pixels. The default swipe duration is 0.2 seconds and the default long-press duration is 1.0 second.

### Screen dimensions and screenshot bytes

```csharp
var (width, height) = await driver.GetScreenSize();
Console.WriteLine($"Screen size: {width}x{height}");

byte[] imageBytes = await driver.Screenshot();
System.IO.File.WriteAllBytes("screenshot.png", imageBytes);
```

Use the byte array for custom image-processing or test-reporting pipelines instead of writing a file directly.

### Unicode input using ADB Keyboard

When ordinary SendKeys cannot enter complex Unicode characters reliably, install [ADB Keyboard](https://github.com/senzhk/ADBKeyBoard/releases) on your own test device and select it as the current input method. In an authorized test environment you can select it using:

```sh
adb -s emulator-5556 shell ime set com.android.adbkeyboard/.AdbIME
```

Focus the input field before entering text. The method is on **AtxElement**, not AtxAgentDriver as shown in the older Vietnamese example:

```csharp
var field = await driver.FindElement(By.Id("com.example:id/email"));
await field.Click();
await field.HumanSendKeyWithAdbKeyboard("Unicode test: Tiếng Việt 🚀");
```

The method accepts delayMs (default 50) and byChar (default false). Restore the normal input method after the test. Availability depends on the installed keyboard and agent version.

### Parallel device testing

Forward a separate host port for each device. For example:

```sh
adb -s emulator-5556 forward tcp:7913 tcp:7912
adb -s emulator-5558 forward tcp:7914 tcp:7912
```

```csharp
var first = new AtxAgentDriver(7913);
var second = new AtxAgentDriver(7914);
await Task.WhenAll(first.TakeScreenshot("device1.png"),
                   second.TakeScreenshot("device2.png"));
```

Use independent drivers and isolated test fixtures. The library is asynchronous; concurrent operations against the same device may interfere with each other.

## License

[MIT](LICENSE). Independent project maintained by [lowji194](https://github.com/lowji194).

## Support the project

If this project is useful, consider starring the repository, reporting issues or supporting ongoing development.

---

## ☕ Buy me a coffee

If you find this project useful, consider buying me a coffee to support its maintenance and development. Thank you!

<p align="center">
  <img src="https://raw.githubusercontent.com/lowji194/lowji194/main/assets/donate-panel.png" width="100%" alt="Ủng hộ TheLoi — PayPal, VietinBank, USDT (BEP20) và Mã QR">
</p>

**PayPal**
```text
theloi194@gmail.com
```

**VietinBank · Nguyễn Thế Lợi**
```text
0963159294
```

**USDT · BNB Smart Chain (BEP20)**
```text
0x51b43240b2f863a4c3697c710819814c8b39b158
```
