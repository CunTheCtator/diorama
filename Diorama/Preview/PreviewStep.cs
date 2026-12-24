namespace Diorama;

public sealed record PreviewStep(Label Label, Statement Statement)
{
    public bool IsText => Statement is DialogueStatement or NarrationStatement;

    public bool IsCommand(string name) => Statement is CommandStatement command && command.Name == name;
}
