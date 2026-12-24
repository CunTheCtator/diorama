namespace Diorama;

public readonly record struct Token(TokenKind Kind, string Value, int Line, int Start, int Length);
