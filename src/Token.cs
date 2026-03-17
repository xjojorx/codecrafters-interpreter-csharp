using System.Runtime.InteropServices;

namespace codecrafters.interpreter;

public struct Token
{
    public TokenType Type { get; set; }
    public string Lexeme { get; set; }
    public object? Literal { get; set; }
    public int Line { get; set; }
    // WARNING: this is the stupidest thing... I need Expr to differ when their token is equivalent and on the same line, or the table from the resolver will match both initializer and increment as the same "assign" expression due to value-based equality
    // this is extremely ugly but I want to focus on continuing with the interpreter instead of fighting the runtime
    // Another solution was changing to a class instead of a struct, which would be ok even if the tokens stop being densely packed. This version is so bad that I may actually come and fix it later
    private long Id { get; set; } = Random.Shared.NextInt64();

    public Token() { }
    public Token(TokenType type, string lexeme, int line, object? literal = null)
    {
        Type = type;
        Lexeme = lexeme;
        Line = line;
        Literal = literal;
    }

    public static Token ParseIdentifier(string lexeme, int line)
    {
        var res = new Token();
        res.Lexeme = lexeme;
        res.Line = line;

        res.Type = lexeme switch
        {
            "and"    => TokenType.And,
            "class"  => TokenType.Class,
            "else"   => TokenType.Else,
            "false"  => TokenType.False,
            "for"    => TokenType.For,
            "fun"    => TokenType.Fun,
            "if"     => TokenType.If,
            "nil"    => TokenType.Nil,
            "or"     => TokenType.Or,
            "print"  => TokenType.Print,
            "return" => TokenType.Return,
            "super"  => TokenType.Super,
            "this"   => TokenType.This,
            "true"   => TokenType.True,
            "var"    => TokenType.Var,
            "while"  => TokenType.While,
            _ => TokenType.Identifier
        };
        if (res.Type == TokenType.Identifier)
        {
            res.Literal = res.Lexeme;
        }
        return res;
    }

    public override string ToString() => Type switch
    {

        TokenType.LeftParen => "LEFT_PAREN ( null",
        TokenType.RightParen => "RIGHT_PAREN ) null",
        TokenType.LeftBrace => "LEFT_BRACE { null",
        TokenType.RightBrace => "RIGHT_BRACE } null",
        TokenType.Eof => "EOF  null",
        TokenType.Comma => "COMMA , null",
        TokenType.Dot => "DOT . null",
        TokenType.Minus => "MINUS - null",
        TokenType.Plus => "PLUS + null",
        TokenType.Semicolon => "SEMICOLON ; null",
        TokenType.Star => "STAR * null",
        TokenType.Slash => "SLASH / null",
        TokenType.Equal => "EQUAL = null",
        TokenType.EqualEqual => "EQUAL_EQUAL == null",
        TokenType.Bang => "BANG ! null",
        TokenType.BangEqual => "BANG_EQUAL != null",
        TokenType.Less => "LESS < null",
        TokenType.LessEqual => "LESS_EQUAL <= null",
        TokenType.Greater => "GREATER > null",
        TokenType.GreaterEqual => "GREATER_EQUAL >= null",
        TokenType.String => $"STRING {Lexeme} {Literal}",
        TokenType.Identifier => $"IDENTIFIER {Lexeme} null",
        TokenType.And   => "AND and null",
        TokenType.Class => "CLASS class null"  ,
        TokenType.Else  => "ELSE else null"   ,
        TokenType.False => "FALSE false null"  ,
        TokenType.For   => "FOR for null"    ,
        TokenType.Fun   => "FUN fun null"    ,
        TokenType.If    => "IF if null"     ,
        TokenType.Nil   => "NIL nil null"    ,
        TokenType.Or    => "OR or null"     ,
        TokenType.Print => "PRINT print null"  ,
        TokenType.Return=> "RETURN return null" ,
        TokenType.Super => "SUPER super null"  ,
        TokenType.This  => "THIS this null"   ,
        TokenType.True  => "TRUE true null"   ,
        TokenType.Var   => "VAR var null"    ,
        TokenType.While => "WHILE while null"  ,
        TokenType.Number => $"NUMBER {Lexeme} {Literal:0.0#####}",

        _ => throw new ArgumentOutOfRangeException()
    };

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
