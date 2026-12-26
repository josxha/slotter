using Slotter.Legal;

namespace Slotter.Components.Legal;

/// <summary>Resource keys of the legal documents.</summary>
public static class LegalText
{
    public static string Label(LegalDocumentKind kind) => $"Legal_{kind}";
}
