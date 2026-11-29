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

## License

[MIT](LICENSE). Independent project maintained by [lowji194](https://github.com/lowji194).
