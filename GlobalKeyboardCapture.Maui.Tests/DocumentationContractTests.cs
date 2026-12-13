namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class DocumentationContractTests
{
    [Fact]
    public void Readme_ExemploDePagina_CorrespondeAoFonteCompilado()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Documentation");
        var readme = File.ReadAllText(Path.Combine(directory, "README.md")).ReplaceLineEndings("\n");
        var section = readme.Split("## Register handlers safely")[1].Split("## Typed gestures")[0];
        var example = section.Split("```csharp\n")[1].Split("```")[0].Trim();
        var compiled = File.ReadAllText(Path.Combine(directory, "CheckoutPage.cs")).ReplaceLineEndings("\n").Trim();
        Assert.Equal(compiled, example);
    }
}
