using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;

namespace AtxSharp.Core;

public readonly record struct Bounds(int Left, int Top, int Right, int Bottom)
{
    public bool IsValid => Left >= 0 && Top >= 0 && Right > Left && Bottom > Top;
    public int CenterX => Left + (Right - Left) / 2;
    public int CenterY => Top + (Bottom - Top) / 2;

    public static bool TryParse(string? value, out Bounds bounds)
    {
        bounds = default;
        var match = Regex.Match(value ?? "", @"^\[(-?\d+),(-?\d+)\]\[(-?\d+),(-?\d+)\]$");
        if (!match.Success) return false;
        var numbers = new int[4];
        for (var i = 0; i < 4; i++)
            if (!int.TryParse(match.Groups[i + 1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        bounds = new Bounds(numbers[0], numbers[1], numbers[2], numbers[3]);
        return bounds.IsValid;
    }
}

public enum SelectorKind { Id, Text, Class, Description, XPath }

public sealed record By(SelectorKind Kind, string Value)
{
    public static By Id(string value) => new(SelectorKind.Id, value);
    public static By Text(string value) => new(SelectorKind.Text, value);
    public static By ClassName(string value) => new(SelectorKind.Class, value);
    public static By Description(string value) => new(SelectorKind.Description, value);
    public static By XPath(string value) => new(SelectorKind.XPath, value);
}

public sealed record UiElement(string ResourceId, string Text, string ClassName, string Description, Bounds Bounds, bool Enabled);

public sealed class UiHierarchy
{
    private readonly XDocument _document;

    public UiHierarchy(string xml)
    {
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 16_000_000
        });
        _document = XDocument.Load(reader);
        if (_document.Root?.Name.LocalName != "hierarchy")
            throw new FormatException("Expected an Android hierarchy XML document.");
    }

    public IReadOnlyList<UiElement> FindAll(By by)
    {
        ArgumentNullException.ThrowIfNull(by);
        var nodes = by.Kind switch
        {
            SelectorKind.XPath => _document.XPathSelectElements(by.Value),
            _ => _document.Descendants("node").Where(node => (string?)node.Attribute(by.Kind switch
            {
                SelectorKind.Id => "resource-id",
                SelectorKind.Text => "text",
                SelectorKind.Class => "class",
                SelectorKind.Description => "content-desc",
                _ => throw new ArgumentOutOfRangeException(nameof(by))
            }) == by.Value)
        };
        var results = new List<UiElement>();
        foreach (var node in nodes)
        {
            if (!Bounds.TryParse((string?)node.Attribute("bounds"), out var bounds)) continue;
            results.Add(new UiElement(
                (string?)node.Attribute("resource-id") ?? "",
                (string?)node.Attribute("text") ?? "",
                (string?)node.Attribute("class") ?? "",
                (string?)node.Attribute("content-desc") ?? "",
                bounds, (string?)node.Attribute("enabled") != "false"));
        }
        return results;
    }
}
