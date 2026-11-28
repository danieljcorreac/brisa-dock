using System.Reflection;
using System.Text.RegularExpressions;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

// WinUI cannot load in this test project, so module coverage is checked against the module
// sources. The app also validates factory coverage at startup.
public sealed partial class WidgetDomainTests
{
    static readonly Type[] DomainTypes =
    [
        typeof(ApplicationWidgets),
        typeof(UsageWidgets),
        typeof(SystemWidgets),
        typeof(MediaWidgets),
        typeof(ProductivityWidgets),
        typeof(CalendarWidgets),
        typeof(WeatherWidgets),
    ];

    static IEnumerable<(string Domain, string Field, WidgetDescriptor Descriptor)> Declared() =>
        DomainTypes.SelectMany(type =>
            type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.FieldType == typeof(WidgetDescriptor))
                .Select(field => (type.Name, field.Name, (WidgetDescriptor)field.GetValue(null)!))
        );

    [Fact]
    public void Every_descriptor_belongs_to_exactly_one_listed_domain()
    {
        var declared = Declared().Select(entry => entry.Descriptor).ToArray();
        Assert.Equal(WidgetCatalog.Domains.Count, DomainTypes.Length);
        Assert.Equal(
            declared.OrderBy(d => d.GalleryOrder),
            WidgetCatalog.Domains.SelectMany(domain => domain).OrderBy(d => d.GalleryOrder)
        );
        Assert.Equal(declared.Length, declared.Select(d => d.Id).Distinct().Count());
        Assert.Equal(declared.Length, declared.Select(d => d.GalleryOrder).Distinct().Count());
        Assert.Equal(
            WidgetCatalog.Descriptors.Select(d => d.Id),
            WidgetCatalog.All.Select(d => d.Id)
        );
    }

    [Fact]
    public void Every_widget_id_constant_has_a_descriptor()
    {
        var ids = typeof(WidgetIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .Order(StringComparer.Ordinal);
        Assert.Equal(
            ids,
            WidgetCatalog.Descriptors.Select(d => d.Id).Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void Every_descriptor_has_exactly_one_module_registration()
    {
        var root = RepositoryRoot();
        var features = Path.Combine(root, "src", "Brisa.WinUI");
        var modules = Directory
            .EnumerateFiles(features, "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Where(text => ModuleClass().IsMatch(text))
            .ToArray();
        var registered = modules
            .SelectMany(text => Registration().Matches(text))
            .Select(match => $"{match.Groups[1].Value}.{match.Groups[2].Value}")
            .Order(StringComparer.Ordinal);
        var declared = Declared()
            .Select(entry => $"{entry.Domain}.{entry.Field}")
            .Order(StringComparer.Ordinal);
        Assert.Equal(declared, registered);

        var composition = File.ReadAllText(Path.Combine(features, "Dock", "WidgetHost.cs"));
        var names = modules.Select(text => ModuleClass().Match(text).Groups[1].Value).ToArray();
        Assert.Equal(DomainTypes.Length, names.Length);
        Assert.All(names, name =>
            Assert.Single(Regex.Matches(composition, $@"\bnew\s+{name}\s*\("))
        );
    }

    static string RepositoryRoot()
    {
        for (
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory != null;
            directory = directory.Parent
        )
            if (File.Exists(Path.Combine(directory.FullName, "Brisa.slnx")))
                return directory.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"class\s+(\w+)\b[^{;]*?:\s*IWidgetModule\b", RegexOptions.Singleline)]
    private static partial Regex ModuleClass();

    [GeneratedRegex(@"\bregistry\.Add\(\s*(\w+Widgets)\.(\w+)\s*,")]
    private static partial Regex Registration();
}
