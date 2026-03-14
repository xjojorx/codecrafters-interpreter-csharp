using System.Globalization;

namespace codecrafters.interpreter;

public static class Commands
{
    
    public static void TokenizeFile(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        if (string.IsNullOrWhiteSpace(fileContents))
        {
            Console.WriteLine("EOF  null"); // Placeholder, replace this line when implementing the scanner
            return;
        }

        var (tokens, ok) = Scanner.Scan(fileContents);

        foreach (var token in tokens)
        {
            Console.WriteLine(token.ToString());
        }
        if (!ok)
        {
            Environment.Exit(65);
        }
    }

}

public static class Scanner
{
    public static (List<Token>, bool) Scan(string source)
    {
        var tokens = new List<Token>(capacity: 1024);

        int i = 0;
        int start;
        int line = 1;
        
        bool ok = true;

        while (i < source.Length)
        {
            char curr = source[i];
            switch (curr)
            {
                case '\n': line++; break;
                case ' ' or '\r' or '\t': break;
                case '(': tokens.Add(new(TokenType.LeftParen, "(", line)); break;
                case ')': tokens.Add(new(TokenType.RightParen, ")", line)); break;
                case '{': tokens.Add(new(TokenType.LeftBrace, "{", line)); break;
                case '}': tokens.Add(new(TokenType.RightBrace, "}", line)); break;
                case ',': tokens.Add(new(TokenType.Comma, ",", line)); break;
                case '.': tokens.Add(new(TokenType.Dot, ".", line)); break;
                case '-': tokens.Add(new(TokenType.Minus, "-", line)); break;
                case '+': tokens.Add(new(TokenType.Plus, "+", line)); break;
                case ';': tokens.Add(new(TokenType.Semicolon, ";", line)); break;
                case '*': tokens.Add(new(TokenType.Star, "*", line)); break;
                case '!':
                {
                    if (i < source.Length-1 && source[i + 1] == '=')
                    {
                        tokens.Add(new(TokenType.BangEqual, "!=", line));
                        i++;
                    }
                    else
                    {
                        tokens.Add(new(TokenType.Bang, "!", line));
                    }
                } break;
                case '=':
                {
                    if (i < source.Length-1 && source[i + 1] == '=')
                    {
                        tokens.Add(new(TokenType.EqualEqual, "==", line));
                        i++;
                    }
                    else
                    {
                        tokens.Add(new(TokenType.Equal, "=", line));
                    }
                } break;
                case '<':
                {
                    if (i < source.Length-1 && source[i + 1] == '=')
                    {
                        tokens.Add(new(TokenType.LessEqual, "<=", line));
                        i++;
                    }
                    else
                    {
                        tokens.Add(new(TokenType.Less, "<", line));
                    }
                } break;
                case '>':
                {
                    if (i < source.Length-1 && source[i + 1] == '=')
                    {
                        tokens.Add(new(TokenType.GreaterEqual, "=", line));
                        i++;
                    }
                    else
                    {
                        tokens.Add(new(TokenType.Greater, ">", line));
                    }
                } break;
                case '/':
                {
                    if (i < source.Length - 1 && source[i + 1] == '/')
                    {
                        //advance both slashes
                        i+=2;
                        //advance until end of line/file
                        while (i < source.Length && source[i] != '\n')
                        {
                            i++;
                        }

                        if (i < source.Length)
                        {
                            line++ ;
                        }
                    }
                    else
                    {
                        tokens.Add(new(TokenType.Slash, "/", line));
                    }
                } break;
                case '"':
                {
                    start = i+1;
                    //consume the start
                    i++;
                    while (i < source.Length && source[i] != '"')
                    {
                        if(source[i] == '\n') line++;
                        i++;
                    }
                    if (i < source.Length)
                    {
                        tokens.Add( new( TokenType.String, 
                            source.Substring(start-1, i-start+2),  
                            line, source.Substring(start, i-start))
                        );
                    }
                    else
                    {
                        LogError(line, $"Unterminated string.");
                        ok = false;
                    }
                } break;
                case var _ when char.IsDigit(curr):
                {
                    start = i;
                    i++;
                    bool dotFound = false;
                    bool end = false;
                    while (i < source.Length && !end)
                    {
                        switch (source[i])
                        {
                            case var c when char.IsDigit(c):
                            {
                                i++;
                            } break;
                            case '.' when !dotFound:
                            {
                                dotFound = true;
                                i++;
                            } break;
                            default: end = true; break;
                        }
                    }

                    string lexeme = source.Substring(start, i-start);
                    tokens.Add(new(TokenType.Number, lexeme, line, double.Parse(lexeme)));
                    
                    //i is past the number's end, recede so it matches once incremented
                    i--;
                } break;
                case var _ when char.IsLetter(curr):
                case '_':
                {
                    //identifier
                    start = i;
                    while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                    {
                        i++;
                    }

                    string lexeme = source.Substring(start, i-start);
                    tokens.Add(Token.ParseIdentifier(lexeme, line));
                    
                    // recede i, so the next iteration points just after the identifier
                    i--;

                } break;
                default:
                {
                    LogError(line, $"Unexpected character: {curr}");
                    ok = false;
                    break;
                }
            }
            i++;
        }
        tokens.Add(new(TokenType.Eof, "", line));
        return (tokens, ok);
    }

    private static void LogError(int line, string msg)
    {
        Console.Error.WriteLine($"[line {line}] Error: {msg}");
    }
    
}


public struct Token
{
    public TokenType Type { get; set; }
    public string Lexeme { get; set; }
    public object? Literal { get; set; }
    public int Line { get; set; }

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