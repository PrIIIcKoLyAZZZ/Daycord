namespace Daycord.Desktop.ViewModels;

internal sealed record TaskInlineDisplayRecord(TaskInlineRecord Record, string Date, string Duration)
{
    public string Description => Record.Description?.ReplaceLineEndings(" ") ?? string.Empty;
    public string Note => Record.Note?.ReplaceLineEndings(" ") ?? string.Empty;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public string Label => string.Join(" · ", new[] { Date, Duration, Description, Note }
        .Where(value => !string.IsNullOrWhiteSpace(value)));
}
