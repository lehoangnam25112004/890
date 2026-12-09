namespace _890.ViewModels;

public class EmailResultViewModel
{
    public required string Title { get; init; }

    public required string Message { get; init; }

    public bool Succeeded { get; init; }
}
