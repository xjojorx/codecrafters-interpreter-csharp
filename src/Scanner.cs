namespace codecrafters.interpreter;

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
                        tokens.Add(new(TokenType.GreaterEqual, ">=", line));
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
