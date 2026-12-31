using System.Collections.Generic;

namespace GambaWhere.Games;

public enum RuleKind
{
    None,
    Money,
    Int,
    Float,
    Toggle,
    Text,
    Combo,
    ItemSearch
}

public sealed record RuleField(
    string Name,
    RuleKind Kind = RuleKind.None,
    string Label = "",
    object? Default = null,
    double? Min = null,
    double? Max = null,
    IReadOnlyList<string>? Options = null,
    int TextMax = 64);
