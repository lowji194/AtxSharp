using AtxSharp.Core;
using System.Text;
using System.Xml;

const string xml = """
<hierarchy rotation="0">
  <node resource-id="app:id/a" text="Same" class="android.widget.Button" content-desc="First" enabled="true" bounds="[0,0][100,100]"/>
  <node resource-id="app:id/b" text="Same" class="android.widget.Button" content-desc="Second" enabled="true" bounds="[100,200][200,300]"/>
  <node resource-id="app:id/invalid" text="Bad" bounds="[0,0][0,0]"/>
</hierarchy>
""";
var count = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    count++;
    Console.WriteLine("PASS: " + name);
}

var hierarchy = new UiHierarchy(xml);
var element = hierarchy.FindAll(By.Id("app:id/b")).Single();
Check(element.Bounds.CenterX == 150 && element.Bounds.CenterY == 250, "Duplicate text does not corrupt ID selection");
Check(hierarchy.FindAll(By.Text("Same")).Count == 2, "Find all by text");
Check(hierarchy.FindAll(By.ClassName("android.widget.Button")).Count == 2, "Find all by class");
Check(hierarchy.FindAll(By.Description("Second")).Single().ResourceId == "app:id/b", "Content description");
Check(hierarchy.FindAll(By.XPath("//node[@resource-id='app:id/b']")).Single() == element, "XPath");
Check(hierarchy.FindAll(By.Id("app:id/invalid")).Count == 0, "Invalid bounds skipped");
Check(!Bounds.TryParse("[0,0][999999999999,2]", out _), "Overflow-safe bounds parsing");
Check(!Bounds.TryParse("garbage", out _), "Malformed bounds rejected");
try
{
    _ = new UiHierarchy("<!DOCTYPE hierarchy [<!ENTITY x SYSTEM 'file:///etc/passwd'>]><hierarchy>&x;</hierarchy>");
    Check(false, "DTD rejected");
}
catch (XmlException) { Check(true, "DTD rejected"); }

var fake = new FakeAdb(xml);
var devices = new DeviceManager(fake);
var list = await devices.ListAsync();
Check(list.Count == 2 && list[1].State == "offline", "Device state parsing");
var driver = devices.Open("serial-A");
var result = await driver.FindElementAsync(By.Id("app:id/b"));
await driver.TapAsync(result);
Check(fake.Commands.Any(c => c.SequenceEqual(new[] {"-s","serial-A","shell","input tap 150 250"})), "Tap uses correct device and bounds");
Check(fake.Commands.Any(c => c.Last().StartsWith("rm -f /data/local/tmp/atxsharp-")), "Temporary dump cleaned");
await driver.SwipeAsync(10, 20, 30, 40, 500);
Check(fake.Commands.Last().Last() == "input swipe 10 20 30 40 500", "Swipe duration in milliseconds");
Check((await driver.ScreenshotAsync()).Length == 8, "Binary screenshot transport");
await driver.OpenLinkAsync(new Uri("https://example.org/test?q=a&b=2"));
Check(fake.Commands.Last().Last().Contains("'https://example.org/test?q=a&b=2'"), "URL argument quoted");
using var cancel = new CancellationTokenSource();
cancel.Cancel();
try { await driver.FindElementAsync(By.Id("missing"), ct: cancel.Token); Check(false, "Cancellation"); }
catch (OperationCanceledException) { Check(true, "Cancellation"); }
Check(await driver.IsOnlineAsync(), "Online device detected");
Check(!await devices.Open("serial-B").IsOnlineAsync(), "Offline device detected");
Check(await driver.GetScreenSizeAsync() == (1080, 1920), "Override display size preferred");
await driver.LongTapAsync(10, 20, 1000);
Check(fake.Commands.Last().Last() == "input swipe 10 20 10 20 1000", "Long tap duration");
await driver.TapAsync(By.Id("app:id/b"));
Check(fake.Commands.Last().Last() == "input tap 150 250", "Atomic selector tap");
var before = fake.Commands.Count;
try { await driver.TapAsync(By.Text("Same")); Check(false, "Ambiguous selector rejected"); }
catch (InvalidOperationException)
{
    Check(!fake.Commands.Skip(before).Any(c => c.Last().StartsWith("input tap")), "Ambiguous selector rejected without tap");
}
try { await driver.OpenLinkAsync(new Uri("file:///tmp/test")); Check(false, "Unsupported scheme rejected"); }
catch (ArgumentException) { Check(true, "Unsupported scheme rejected"); }
try { await driver.SwipeAsync(-1, 0, 1, 1); Check(false, "Negative coordinates rejected"); }
catch (ArgumentOutOfRangeException) { Check(true, "Negative coordinates rejected"); }
await ConcurrencyChecks.RunAsync(Check);
Console.WriteLine($"All {count} smoke checks passed.");

sealed class FakeAdb(string xml) : IAdbTransport
{
    public List<string[]> Commands { get; } = [];
    public Task<byte[]> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Commands.Add(arguments.ToArray());
        if (arguments[0] == "devices") return Text("List of devices attached\nserial-A\tdevice\nserial-B\toffline\n");
        if (arguments.Last() == "wm size") return Text("Physical size: 1440x2560\nOverride size: 1080x1920\n");
        if (arguments.Contains("screencap")) return Task.FromResult<byte[]>([137,80,78,71,13,10,26,10]);
        if (arguments.Last().StartsWith("cat ")) return Text(xml);
        return Text("OK");
    }
    private static Task<byte[]> Text(string value) => Task.FromResult(Encoding.UTF8.GetBytes(value));
}
