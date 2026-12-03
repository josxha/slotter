namespace Slotter.Common;

/// <summary>Localizable message: resource key plus raw arguments, formatted by the UI.</summary>
/// <remarks>Arguments are strings, numbers or feature-specific values that the feature's UI formats
/// (e.g. dates and time ranges in opening hours).</remarks>
public sealed record Message(string Key, params object[] Args);
