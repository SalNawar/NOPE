/// <summary>
/// The citation as a paper on the desk (Saleh 2026-10-07: "I like the violation
/// slip better", "think of a traffic violation"; 2026-10-20: "no extra confirm
/// steps"; D15): an off-white slip with a dark header rule that prints from the
/// counter's edge after a wrong call and lies there like any paper. It has no
/// button: the day goes on at once. Engine-free: the words come from the verdict
/// (CaseVerdict.citationReason, citationDetail, citationConsequence).
/// </summary>
public static class CitationSlip
{
    /// <summary>The slip's form number (it prints in the header).</summary>
    public const string Number = "TV-1";

    /// <summary>The header rule's colour (dark: never the red banner of the old panel).</summary>
    public const string Rule = "#101114";

    /// <summary>The slip's paper tint (off-white).</summary>
    public const string Paper = "#F4F1E8";

    /// <summary>The slip's width over its height: a wide, short slip (a traffic ticket), so lifted to read it fits the screen (a tall one at 1.3 times a sheet lifted to 1934 px at 1920x1080).</summary>
    public const float Aspect = 1.28f;

    /// <summary>The slip's height on the desk next to a sheet (the same as a sheet's).</summary>
    public const float Scale = 1f;

    /// <summary>The slip's page: <paramref name="title"/> (the notice's name) in the header, then the mistake, the rule broken with its values, and the warning or penalty, one paragraph each, top to bottom.</summary>
    public static FormSpec SpecOf(string title, string reason, string detail, string consequence) => new FormSpec
    {
        formNumber = Number,
        title = title ?? string.Empty,
        blocks = new[]
        {
            new FormBlock { kind = FormBlockKind.Header },
            new FormBlock { kind = FormBlockKind.Paragraph, text = reason ?? string.Empty },
            new FormBlock { kind = FormBlockKind.Paragraph, text = detail ?? string.Empty },
            new FormBlock { kind = FormBlockKind.Paragraph, text = consequence ?? string.Empty },
        },
        look = new FormLook { frame = FormFrame.TopBand, accent = Rule, paper = Paper, aspect = Aspect, scale = Scale },
    };
}
