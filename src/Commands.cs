using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace codecrafters.interpreter;

public class Commands
{
    
    public static void TokenizeFile(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        if (string.IsNullOrWhiteSpace(fileContents))
        {
            Console.WriteLine("EOF  null"); // Placeholder, replace this line when implementing the scanner
            return;
        }
        
        throw new NotImplementedException("Scanner not implemented");
    }
}


public struct Token
{
    public TokenType Type { get; set; }
    public string Lexeme { get; set; }
    public object? Literal { get; set; }
    public int Line { get; set; }
}

public enum TokenType: byte
{
    // Single-character tokens.
    LeftParen, RightParen, LeftBrace, RightBrace,
    Comma, Dot, Minus, Plus, Semicolon, Slash, Star,

    // One or two character tokens.
    Bang, BangEqual,
    Equal, EqualEqual,
    Greater, GreaterEqual,
    Less, LessEqual,

    // Literals.
    Identifier, String, Number,

    // Keywords.
    And, Class, Else, False, Fun, For, If, Nil, Or,
    Print, Return, Super, This, True, Var, While,

    Eof
}