using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;

namespace codecrafters.interpreter;

using LoxProgram = List<Stmt>;

public static class Commands
{
    
    public static void TokenizeFile(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        if (string.IsNullOrWhiteSpace(fileContents))
        {
            Console.WriteLine("EOF  null");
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

    public static void ParseFile(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        var (tokens, ok) = Scanner.Scan(fileContents);
        if (!ok)
        {
            Console.Error.WriteLine($"Invalid input");
            Environment.Exit(65);
        }

        (var exp, _, ok) = Parser.ParseExpression(CollectionsMarshal.AsSpan(tokens), 0);
        if (!ok)
        {
            Environment.Exit(65);
        }

        Console.WriteLine(Parser.SerializeExpr(exp));
    }

    public static void EvaluateFile(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        var (tokens, ok) = Scanner.Scan(fileContents);
        if (!ok)
        {
            Console.Error.WriteLine($"Invalid input");
            Environment.Exit(65);
        }

        (var exp, _, ok) = Parser.ParseExpression(CollectionsMarshal.AsSpan(tokens), 0);
        if (!ok)
        {
            Environment.Exit(65);
        }

        (var res, ok) = Interpreter.Evaluate(exp);
        if(!ok)
        {
            Environment.Exit(70);
        }
        Console.WriteLine(res);
        
    }

    public static void Run(string filename)
    {
        string fileContents = File.ReadAllText(filename);

        var (tokens, ok) = Scanner.Scan(fileContents);
        if (!ok)
        {
            Console.Error.WriteLine($"Invalid input");
            Environment.Exit(65);
        }

        (var exp, ok) = Parser.Parse(CollectionsMarshal.AsSpan(tokens));
        if (!ok)
        {
            Environment.Exit(65);
        }

        var exitCode = Interpreter.Interpret(exp);
        Environment.Exit(exitCode);
    }

}

public static class Interpreter
{
    public static int Interpret(LoxProgram program)
    {
        foreach (var stmt in program)
        {
            bool ok = Execute(stmt);
            if (!ok)
            {
                return 70;
            }
        }

        return 0;
    }

    public static bool Execute(Stmt stmt)
    {
        LoxValue ret;
        bool ok = false;
        switch (stmt)
        {
            case Stmt.Print print:
                (ret, ok) = Evaluate(print.expression);
                if(ok) Console.WriteLine(ret);
                break;
            case Stmt.Expression expr:
                (_, ok) = Evaluate(expr.expression);
                break;
        }

        return ok;
    }
    
    public static (LoxValue, bool) Evaluate(Expr expression)
        => expression switch
        {
            Literal lit => (LoxValue.FromValue(lit.value), true),
            Grouping { expr: var expr } => Evaluate(expr),
            Unary un => EvaluateUnary(un.Operator, un.right),
            Binary bin => EvaluateBinary(bin.left, bin.Operator, bin.right),
            _ => throw new ArgumentOutOfRangeException(nameof(expression), expression, null)
        };

    private static (LoxValue, bool) EvaluateUnary(Token oper, Expr right)
    {
        var (val, ok) = Evaluate(right);
        if (!ok) return (new(LoxType.Nil, null), false);

        switch (oper.Type)
        {
            case TokenType.Bang:
                return (!val.AsBool(), true);
            case TokenType.Minus:
                if (val.Type != LoxType.Number)
                {
                    LogError(oper.Line, "Operand must be a number.");
                    return (new(LoxType.Nil, null), false);
                }
                return (-val.AsDouble(), true);
            default:
                return (new(LoxType.Nil, null), false);
        }
    }

    private static (LoxValue, bool) EvaluateBinary(Expr left, Token oper, Expr right)
    {
        var (v1, ok) = Evaluate(left);
        if (!ok) return (new(LoxType.Nil, null), false);
        
        (var v2, ok) = Evaluate(right);
        if (!ok) return (new(LoxType.Nil, null), false);

        return oper.Type switch
        {
            TokenType.Plus => Addition(v1, v2, oper.Line),
            TokenType.Minus => Subtraction(v1, v2, oper.Line),
            TokenType.Star => Multiplication(v1, v2, oper.Line),
            TokenType.Slash => Division(v1, v2, oper.Line),
            TokenType.Greater => Greater(v1,v2, oper.Line),
            TokenType.GreaterEqual => GreaterEqual(v1 , v2, oper.Line),
            TokenType.Less => Less(v1, v2, oper.Line),
            TokenType.LessEqual => LessEqual(v1, v2, oper.Line),
            TokenType.EqualEqual => Equal(v1,v2, oper.Line),
            TokenType.BangEqual => NotEqual(v1, v2, oper.Line),
            _ => throw new ArgumentOutOfRangeException()
        };
    }


    private static (LoxValue, bool) Addition(LoxValue v1, LoxValue v2, int line )
    {
        if (v1.Type == LoxType.Number && v2.Type == LoxType.Number)
        {
            return (v1.AsDouble() + v2.AsDouble(), true);
        }
        if (v1.Type == LoxType.String && v2.Type == LoxType.String)
        {
            return (v1.AsString() + v2.AsString(), true);
        }
        LogError(line, "Operands must be two numbers or two strings.");
        return (new(LoxType.Nil, null), false);
    }
    private static (LoxValue, bool) Subtraction(LoxValue v1, LoxValue v2, int line)
    {
        if (v1.Type != LoxType.Number || v2.Type != LoxType.Number)
        {
            LogError(line, "Operands must be numbers.");
            return (0, false);
        }

        return (v1.AsDouble() - v2.AsDouble(), true);
    }
    private static (LoxValue, bool) Multiplication(LoxValue v1, LoxValue v2, int line)
    {
        if (v1.Type != LoxType.Number || v2.Type != LoxType.Number)
        {
            LogError(line, "Operands must be numbers.");
            return (0, false);
        }

        return (v1.AsDouble() * v2.AsDouble(), true);
    }
    private static (LoxValue, bool) Division(LoxValue v1, LoxValue v2, int line)
    {
        if (v1.Type != LoxType.Number || v2.Type != LoxType.Number)
        {
            LogError(line, "Operands must be numbers.");
            return (0, false);
        }

        if (v2.AsDouble() == 0)
        {
            return (double.NaN, true);
        }

        return (v1.AsDouble() / v2.AsDouble(), true);
    }

    private enum CompareResult : byte { Lt, Eq, Gt }

    private static (CompareResult, bool) Compare(LoxValue v1, LoxValue v2, int line)
    {
        if (v1.Type != LoxType.Number || v2.Type != LoxType.Number)
        {
            LogError(line, "Operands must be numbers.");
            return (0, false);
        }

        var d1 = v1.AsDouble();
        var d2 = v2.AsDouble();
        return (d1 - d2) switch
        {
            > 0 => (CompareResult.Gt, true),
            < 0 => (CompareResult.Lt, true),
            0 => (CompareResult.Eq, true),
            double.NaN => (0, false),
        };
        
    }
    private static (bool, bool) Equal(LoxValue v1, LoxValue v2, int line)
    {
        return (v1.Type, v2.Type) switch
        {
            var (a, b) when a != b => (false, true), //different types are not equal
            (LoxType.Number, LoxType.Number) => (v1.AsDouble() == v2.AsDouble(), true),
            (LoxType.Nil, LoxType.Nil) => (true, true),
            (LoxType.Boolean, LoxType.Boolean) => (v1.AsBool() == v2.AsBool(), true),
            (LoxType.String, LoxType.String) => (v1.AsString() == v2.AsString(), true),
            _ => (false, false)
        };
    }
    private static (bool, bool) NotEqual(LoxValue v1, LoxValue v2, int line)
    {
        var (cmp, ok) = Equal(v1, v2, line);
        if (!ok) return (false, false);
        return (!cmp, true);
    }
    private static (bool, bool) Greater(LoxValue v1, LoxValue v2, int line)
    {
        var (cmp, ok) = Compare(v1, v2, line);
        if (!ok) return (false, false);
        return (cmp == CompareResult.Gt, true);
    }
    private static (bool, bool) GreaterEqual(LoxValue v1, LoxValue v2, int line)
    {
        var (cmp, ok) = Compare(v1, v2, line);
        if (!ok) return (false, false);
        return (cmp == CompareResult.Eq ||cmp == CompareResult.Gt, true);
    }
    private static (bool, bool) Less(LoxValue v1, LoxValue v2, int line) {
        var (cmp, ok) = Compare(v1, v2, line);
        if (!ok) return (false, false);
        return (cmp == CompareResult.Lt, true);
    }
    private static (bool, bool) LessEqual(LoxValue v1, LoxValue v2, int line)
    {
        var (cmp, ok) = Compare(v1, v2, line);
        if (!ok) return (false, false);
        return (cmp == CompareResult.Eq ||cmp == CompareResult.Lt, true);
    }
    
    
    private static void LogError(int line, string msg)
    {
        Console.Error.WriteLine($"{msg}\n[line {line}]");
    }
}

public class LoxValue
{
    public LoxType Type { get; set; } 
    public object? Value { get; set; }

    public LoxValue(LoxType type, object? value)
    {
        Type = type;
        Value = value;
    }

    public static LoxValue FromValue<T>(T value) => value switch
    {
        null => new(LoxType.Nil, null),
        double => new(LoxType.Number, value),
        int => new(LoxType.Number, value),
        string => new(LoxType.String, value),
        bool => new(LoxType.Boolean, value),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static implicit operator LoxValue(double val) => FromValue(val);
    public static implicit operator LoxValue(string val) => FromValue(val);
    public static implicit operator LoxValue(bool val) => FromValue(val);

    public double AsDouble()
    {
        if (Type != LoxType.Number) throw new Exception("Not a number");
        return (double)Value!;
    }
    
    public string AsString()
    {
        if (Type != LoxType.String) throw new Exception("Not a string");
        return (string)Value!;
    }
    
    public bool AsBool()
    {
        if(Type == LoxType.Boolean) return (bool)Value!;
        return Value is not null;
    }

    public override string ToString()
    {
        return Type switch
        {
            LoxType.Nil => "nil",
            LoxType.Boolean => AsBool() ? "true" : "false",
            LoxType.Number => $"{AsDouble()}",
            LoxType.String => AsString(),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

}

public enum LoxType : byte
{
    Nil, Boolean, Number, String
}