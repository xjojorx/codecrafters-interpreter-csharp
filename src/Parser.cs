using System.Diagnostics;
using System.Net.Security;
using System.Security.AccessControl;
using System.Text;

namespace codecrafters.interpreter;

using LoxProgram = List<Stmt>;

public static class Parser
{
    private const int MaxArguments = 255;
    
    public static (LoxProgram, bool) Parse(ReadOnlySpan<Token> tokens)
    {
        List<Stmt> statements = new(capacity: 1024);
        int idx = 0;
        while (idx < tokens.Length && tokens[idx].Type != TokenType.Eof)
        {
            var (stmt, nextIdx, ok) = ParseStatement(tokens, idx);
            if (!ok) return (statements, false);
            
            statements.Add(stmt);
            idx = nextIdx;
        }
        return (statements, true);
    }

    private static (Stmt, int, bool) ParseStatement(ReadOnlySpan<Token> tokens, int idx)
    {
        var token = tokens[idx];
        Stmt stmt;
        int nextIdx;
        bool ok;
        switch (token.Type)
        {
            case TokenType.Print:
                (stmt, nextIdx, ok) = ParsePrint(tokens, idx);
                return (stmt, nextIdx, ok);
            case TokenType.Var:
                return ParseVar(tokens, idx);
            case TokenType.Fun:
                return ParseFun(tokens, idx+1, "function");
            case TokenType.Return:
                return ParseReturn(tokens, idx);
            case TokenType.LeftBrace:
                return ParseBlock(tokens, idx + 1);
            case TokenType.If:
                return ParseIf(tokens, idx + 1);
            case TokenType.While:
                return ParseWhile(tokens, idx + 1);
            case TokenType.For:
                return ParseFor(tokens, idx + 1);
            default:
                (stmt, nextIdx, ok)  = ParseExpressionStatement(tokens, idx);
                return (stmt, nextIdx, ok);
                
        }
        
    }

    private static (Stmt, int, bool) ParsePrint(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParseExpression(tokens, idx+1);
        if(!ok) return (new Stmt.Expression(expr), next, ok);
        
        if (tokens[next].Type != TokenType.Semicolon)
        {
            LogError(tokens[next].Line, "Expect ';' after value.");
            return (new Stmt.Expression(expr), next, false);
        }

        return (new Stmt.Print(expr), next + 1, true);

    }
    
    private static (Stmt, int, bool) ParseVar(ReadOnlySpan<Token> tokens, int idx)
    {
        //idx = var, idx+1 = ident, idx+2 = '=', idx+3 = init
        var identToken = tokens[idx+1];
        if (identToken.Type != TokenType.Identifier)
        {
            LogError(identToken.Line, "Expect variable name.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }
        string name = (string)identToken.Literal!;
        Expr? initializer = null;
        int next = idx + 2;
        
        if (tokens[next].Type == TokenType.Equal)
        {
            (initializer, next, var ok) = ParseExpression(tokens, next+1);
            if(!ok) return (new Stmt.Expression(initializer), next, ok);
        }
        
        
        if (tokens[next].Type != TokenType.Semicolon)
        {
            LogError(tokens[next].Line, "Expect ';' after value.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        return (new Stmt.Var(name, initializer), next + 1, true);

    }

    private static (Stmt, int, bool) ParseFun(ReadOnlySpan<Token> tokens, int idx, string kind)
    {
        if (tokens[idx].Type != TokenType.Identifier)
        {
            LogError(tokens[idx].Line, $"Expect {kind} name.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        var name = tokens[idx];
        
        int next = idx + 1;
        if (tokens[next].Type != TokenType.LeftParen)
        {
            LogError(tokens[idx].Line, $"Expect '(' after {kind} name.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        next++;
        
        bool ok = true;
        List<Token> args = new List<Token>();
        if (tokens[next].Type != TokenType.RightParen)
        {
            bool hasNext;
            do
            {
                hasNext = false;
                if (tokens[next].Type != TokenType.Identifier)
                {
                    return (new Stmt.Expression(Literal.Nil), -1, false);
                }
                
                args.Add(tokens[next]);
                next++;
                
                if (tokens[next].Type == TokenType.Comma)
                {
                    hasNext = true;
                    next++;
                    
                    if (args.Count == MaxArguments)
                    {
                        LogError(tokens[next].Line, $"Can't have more than {MaxArguments} arguments.");
                        // return (new Stmt.Expression(Literal.Nil), -1, false);
                    }
                }
            } while (hasNext);
        }

        if (tokens[next].Type != TokenType.RightParen)
        {
            LogError(tokens[next].Line, "Expect ')' after parameters.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }
        next++;
        
        if (tokens[next].Type != TokenType.LeftBrace)
        {
            LogError(tokens[next].Line, $"Expect '{{' before {kind} body.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }
        next++;

        (var body, next, ok) = ParseBlock(tokens, next);
        if (!ok) return (new Stmt.Expression(Literal.Nil), -1, false);

        return (new Stmt.Fun(name, args, body), next, true);

    }

    private static (Stmt, int, bool) ParseReturn(ReadOnlySpan<Token> tokens, int idx)
    {
        Token keyword = tokens[idx];
        Debug.Assert(keyword.Type == TokenType.Return ,"Parse return expect idx to match the return keyword");

        int next = idx + 1;
        bool ok = true;

        Expr val = Literal.Nil;
        if (tokens[next].Type != TokenType.Semicolon)
        {
            (val, next, ok) = ParseExpression(tokens, next);
        }

        if (tokens[next].Type != TokenType.Semicolon)
        {
            LogError(tokens[next].Line, "Expect ';' after return value.");
        }

        return (new Stmt.Return(val), next+1, ok);
    }

    private static (Stmt.Block, int, bool) ParseBlock(ReadOnlySpan<Token> tokens, int idx)
    {
        List<Stmt> statements = new List<Stmt>(capacity: 64);
        int next = idx;
        bool ok = true;
        while (next < tokens.Length && tokens[next].Type != TokenType.RightBrace)
        {
            (var stmt, next, ok) = ParseStatement(tokens, next);
            if(!ok) return (new Stmt.Block(statements), -1, false);
            
            statements.Add(stmt);
        }

        if (next == tokens.Length || tokens[next].Type != TokenType.RightBrace)
        {
            LogError(tokens[Math.Min(next, tokens.Length-1)].Line, "Expect '}' after block.");
            return (new Stmt.Block(statements), -1, false);
        }
        return (new Stmt.Block(statements), next+1, true);
    }

    private static (Stmt, int, bool) ParseIf(ReadOnlySpan<Token> tokens, int idx)
    {
        if (tokens[idx].Type != TokenType.LeftParen)
        {
            LogError(tokens[idx].Line, "Expect '(' after 'if'.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        var (cond, next, ok) = ParseExpression(tokens, idx + 1);
        if(!ok) return (new Stmt.Expression(cond), next, false);
        
        if (tokens[next].Type != TokenType.RightParen)
        {
            LogError(tokens[next].Line, "Expect ')' after if condition.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        (var thenBranch, next, ok) = ParseStatement(tokens, next+1);
        if(!ok) return (thenBranch, next, false);

        Stmt? elseBranch = null;
        if (tokens[next].Type == TokenType.Else)
        {
            (elseBranch, next, ok) = ParseStatement(tokens, next + 1);
            if(!ok) return (thenBranch, next, false);
        }

        return (new Stmt.If(cond, thenBranch, elseBranch), next, true);
    }
    private static (Stmt, int, bool) ParseWhile(ReadOnlySpan<Token> tokens, int idx)
    {
        if (tokens[idx].Type != TokenType.LeftParen)
        {
            LogError(tokens[idx].Line, "Expect '(' after 'while'.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        var (cond, next, ok) = ParseExpression(tokens, idx + 1);
        if(!ok) return (new Stmt.Expression(cond), next, false);
        
        if (tokens[next].Type != TokenType.RightParen)
        {
            LogError(tokens[next].Line, "Expect ')' after while condition.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        (var body, next, ok) = ParseStatement(tokens, next+1);
        if(!ok) return (body, next, false);

        return (new Stmt.While(cond, body), next, true);
    }
    
    private static (Stmt, int, bool) ParseFor(ReadOnlySpan<Token> tokens, int idx)
    {
        if (tokens[idx].Type != TokenType.LeftParen)
        {
            LogError(tokens[idx].Line, "Expect '(' after 'for'.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        Stmt? initializer = null;
        int next = idx + 1;
        bool ok = true;
        switch (tokens[next].Type)
        {
            case TokenType.Semicolon:
                initializer = null;
                next++;
                break;
            case TokenType.Var:
                (initializer, next, ok) = ParseVar(tokens, next);
                if(!ok) return (initializer, next, false);
                break;
            default:
                (initializer, next, ok) = ParseExpressionStatement(tokens, next);
                if(!ok) return (initializer, next, false);
                break;
        }
        
        //condition
        Expr cond;
        switch (tokens[next].Type)
        {
            case TokenType.Semicolon:
                cond = new Literal(true);
                next++;
                break;
            default:
                (cond, next, ok) = ParseExpression(tokens, next);
                if(!ok) return (new Stmt.Expression(Literal.Nil), -1, false);
                break;
        }
        
        if (tokens[next].Type != TokenType.Semicolon)
        {
            LogError(tokens[next].Line, "Expect ';' after loop condition.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        next++;
        
        Expr? increment;
        switch (tokens[next].Type)
        {
            case TokenType.RightParen:
                increment = null;
                break;
            default:
                (increment, next, ok) = ParseExpression(tokens, next);
                if(!ok) return (new Stmt.Expression(Literal.Nil), -1, false);
                break;
        }
        
        if (tokens[next].Type != TokenType.RightParen)
        {
            LogError(tokens[next].Line, "Expect ')' after for clauses.");
            return (new Stmt.Expression(Literal.Nil), -1, false);
        }

        (var body, next, ok) = ParseStatement(tokens, next + 1);
        if(!ok) return (new Stmt.Expression(Literal.Nil), -1, false);

        var loopBody = body;
        if (increment is not null)
        {
            loopBody = new Stmt.Block([body, new Stmt.Expression(increment)]);
        }
        var loop = new Stmt.While(cond, loopBody);

        Stmt block = loop;

        if (initializer is not null)
        {
            block = new Stmt.Block([initializer, loop]);
        }
        

        return (block, next, true);
    }
    
    private static (Stmt, int, bool) ParseExpressionStatement(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParseExpression(tokens, idx);
        if(!ok) return (new Stmt.Expression(expr), next, ok);

        if (tokens[next].Type != TokenType.Semicolon)
        {
            LogError(tokens[next].Line, "Expect ';' after expression.");
            return (new Stmt.Expression(expr), next, false);
        }

        return (new Stmt.Expression(expr), next + 1, true);
    }

    public static (Expr, int, bool) ParseExpression(ReadOnlySpan<Token> tokens, int idx)
    {
        return ParseAssignment(tokens, idx);
    }

    public static (Expr, int, bool) ParseAssignment(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParseOr(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        if (tokens[next].Type == TokenType.Equal)
        {
            var eq = tokens[next];
            (var val, next, ok) = ParseAssignment(tokens, next + 1);
            if (!ok) return (Literal.Nil, -1, false);

            if (expr is Variable nameToken)
            {
                return (new Assign(nameToken.name, val), next, true);
            }
            
            LogError(eq.Line, "Invalid assignment target");
        }

        return (expr, next, true);
    }

    private static (Expr, int, bool) ParseOr(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParseAnd(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        while (tokens[next].Type == TokenType.Or)
        {
            var op = tokens[next];
            (var right, next, ok) = ParseAnd(tokens, next + 1);
            if (!ok) return (Literal.Nil, -1, false);
            expr = new Logical(expr, op, right);
        }

        return (expr, next, true);
    }
    
    private static (Expr, int, bool) ParseAnd(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParseEquality(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        while (tokens[next].Type == TokenType.And)
        {
            var op = tokens[next];
            (var right, next, ok) = ParseEquality(tokens, next + 1);
            if (!ok) return (Literal.Nil, -1, false);
            expr = new Logical(expr, op, right);
        }

        return (expr, next, true);
    }
    
    private static (Expr, int, bool) ParseEquality(ReadOnlySpan<Token> tokens, int idx)
    {
        //equality chains are binary operations between comparison results (since comparisons happen just before equality)
        var (expr, nextIdx, ok) = ParseComparison(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        var nextToken = tokens[nextIdx];
        while (nextToken.Type is TokenType.EqualEqual or TokenType.BangEqual)
        {
            var oper = nextToken;

            (var right, nextIdx, ok) = ParseComparison(tokens, nextIdx + 1);
            if (!ok) return (Literal.Nil, -1, false);
            
            expr = new Binary(expr, oper, right);
            nextToken = tokens[nextIdx];
        }

        return (expr, nextIdx, true);
        
    }
    private static (Expr, int, bool) ParseComparison(ReadOnlySpan<Token> tokens, int idx)
    {
        //comparisons are binary operations between terms (since terms happen just before comparisons)
        var (expr, nextIdx, ok) = ParseTerm(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        var nextToken = tokens[nextIdx];
        while (nextToken.Type is TokenType.Greater or TokenType.GreaterEqual or TokenType.Less or TokenType.LessEqual)
        {
            var oper = nextToken;

            (var right, nextIdx, ok) = ParseTerm(tokens, nextIdx + 1);
            if (!ok) return (Literal.Nil, -1, false);
            
            expr = new Binary(expr, oper, right);
            nextToken = tokens[nextIdx];
        }

        return (expr, nextIdx, true);
    }
    private static (Expr, int, bool) ParseTerm(ReadOnlySpan<Token> tokens, int idx)
    {
        //parse as an addition/substraction chain of multiple operands. Those operands being expresions of higher precedence (factors are the next level)
        var (expr, nextIdx, ok) = ParseFactor(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        //while the next token is an operand of the same level of precedence, keep adding to the right side of the  expression
        var nextToken = tokens[nextIdx];
        while (nextToken.Type is TokenType.Minus or TokenType.Plus)
        {
            var oper = nextToken;

            (var right, nextIdx, ok) = ParseFactor(tokens, nextIdx + 1);
            if (!ok) return (Literal.Nil, -1, false);

            expr = new Binary(expr, oper, right);
            nextToken = tokens[nextIdx];
        }

        return (expr, nextIdx, true);
    }
    private static (Expr, int, bool) ParseFactor(ReadOnlySpan<Token> tokens, int idx)
    {
        //parse as a multiplication or division of multiple operands (a * b * c / d * e / f...)
        //take first operand, which has to be a unary expresion (number literal or unary('-' , number literal))
        var (expr, nextIdx, ok) = ParseUnary(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        //while the next token is an operand of the same level of precedence, keep adding to the right side of the  expression
        var nextToken = tokens[nextIdx];
        while (nextToken.Type is TokenType.Star or TokenType.Slash)
        {
            var oper = nextToken;

            (var right, nextIdx, ok) = ParseUnary(tokens, nextIdx + 1);
            if (!ok) return (Literal.Nil, -1, false);

            expr = new Binary(expr, oper, right);
            
            nextToken = tokens[nextIdx];
        }

        return (expr, nextIdx, true);

    }
    private static (Expr, int, bool) ParseUnary(ReadOnlySpan<Token> tokens, int idx)
    {
        var token = tokens[idx];
        if (token.Type == TokenType.Bang || token.Type == TokenType.Minus)
        {
            var (expr, nextIdx, ok) = ParseUnary(tokens, idx + 1);
            if (!ok) return (Literal.Nil, -1, false);

            return (new Unary(token, expr), nextIdx, true);
        }

        return ParseCall(tokens, idx);
    }

    private static (Expr, int, bool) ParseCall(ReadOnlySpan<Token> tokens, int idx)
    {
        var (expr, next, ok) = ParsePrimary(tokens, idx);
        if (!ok) return (Literal.Nil, -1, false);

        while (true)
        {
            if (tokens[next].Type != TokenType.LeftParen)
            {
                break;
            }

            (expr, next, ok) = FinishCall(tokens, next + 1, expr);
            if (!ok) return (Literal.Nil, -1, false);
        }

        return (expr, next, true);
    }

    private static (Expr, int, bool) FinishCall(ReadOnlySpan<Token> tokens, int idx, Expr callee)
    {
        List<Expr> arguments = new List<Expr>();
        int next = idx;
        bool ok;
        if (tokens[next].Type != TokenType.RightParen)
        {
            bool hasNext;
            do
            {
                hasNext = false;
                (var arg, next, ok) = ParseExpression(tokens, next);
                if (!ok) return (Literal.Nil, -1, false);
                
                arguments.Add(arg);
                if (tokens[next].Type == TokenType.Comma)
                {
                    hasNext = true;
                    next++;
                    
                    if (arguments.Count == MaxArguments)
                    {
                        LogError(tokens[next].Line, $"Can't have more than {MaxArguments} arguments.");
                        // return (Literal.Nil, -1, false);
                    }
                }
            } while (hasNext);
        }
        //check )
        Token paren = tokens[next];
        if (paren.Type != TokenType.RightParen)
        {
            LogError(paren.Line, "Expect ') after arguments");
            return (Literal.Nil, -1, false);
        }

        return (new Call(callee, paren, arguments), next+1, true);
    }
    
    
    private static (Expr, int, bool) ParsePrimary(ReadOnlySpan<Token> tokens, int idx)
    {
        var token = tokens[idx];
        switch (token.Type)
        {
            case TokenType.False:
                return (new Literal(false), idx + 1, true);
            case TokenType.True:
                return (new Literal(true), idx + 1, true);
            case TokenType.Nil:
                return (Literal.Nil, idx + 1, true);
            case TokenType.Number or TokenType.String:
                return (new Literal(token.Literal), idx + 1, true);
            case TokenType.LeftParen:
                var (expr, nextIdx, ok) = ParseExpression(tokens, idx + 1);
                if (!ok) return (Literal.Nil, -1, false);
                if (tokens[nextIdx].Type != TokenType.RightParen)
                {
                    LogError(tokens[nextIdx].Line, "Expect ')' after expression.");
                    return (Literal.Nil, -1, false);
                }
                return (new Grouping(expr), nextIdx + 1, true);
            case TokenType.Identifier:
                return (new Variable(token), idx+1, true);
            default:
                LogError(tokens[idx].Line, "Expected expression.");
                return (Literal.Nil, -1, false);
        }
    }

    public static string SerializeExpr(Expr expr) => expr switch
    {
        Binary bin => Parenthesize(bin.Operator.Lexeme, bin.left, bin.right),
        Grouping grp => Parenthesize("group", grp.expr),
        Literal {value: true} => "true",
        Literal {value: false} => "false",
        Literal {value: double num} => $"{num:0.0#####}",
        Literal lit => lit.value?.ToString() ?? "nil",
        Unary un => Parenthesize(un.Operator.Lexeme, un.right),
        _ => throw new Exception()
    };

    private static string Parenthesize(string name, params ReadOnlySpan<Expr> exprs)
    {
        StringBuilder sb = new StringBuilder($"({name}");
        foreach (var expr in exprs)
        {
            sb.Append(' ');
            sb.Append(SerializeExpr(expr));
        }

        sb.Append(')');
        return sb.ToString();
    }
    
    private static void LogError(int line, string msg)
    {
        Console.Error.WriteLine($"[line {line}] Error: {msg}");
    }
}

public abstract record Expr; 
public record Binary(Expr left, Token Operator, Expr right) : Expr;
public record Logical(Expr left, Token Operator, Expr right) : Expr;
public record Grouping(Expr expr): Expr;
public record Literal(object? value): Expr
{
    public static readonly Literal Nil = new Literal(value: null);
};
public record Unary(Token Operator, Expr right): Expr;
public record Variable(Token name): Expr;
public record Assign(Token name, Expr value): Expr;
public record Call(Expr callee, Token paren, List<Expr> arguments) : Expr;


public abstract record Stmt
{
    public record Expression(Expr expression) : Stmt;
    public record Print(Expr expression) : Stmt;

    public record Var(String name, Expr? initializer): Stmt;
    public record Fun(Token name, List<Token> args, Block body): Stmt;

    public record Block(List<Stmt> statements) : Stmt;

    public record If(Expr condition, Stmt then, Stmt? elseBranch) : Stmt;

    public record While(Expr condition, Stmt body) : Stmt;
    public record Return(Expr expression): Stmt;
}