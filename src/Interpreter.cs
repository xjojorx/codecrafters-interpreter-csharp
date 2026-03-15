using System.Runtime.InteropServices.ComTypes;

namespace codecrafters.interpreter;

using LoxProgram = List<Stmt>;

public static class Interpreter
{
    public static int Interpret(LoxProgram program)
    {
        var globalEnv = InitGlobalEnvironment();
        foreach (var stmt in program)
        {
            bool ok = Execute(stmt, globalEnv);
            if (!ok)
            {
                return 70;
            }
        }

        return 0;
    }

    public static bool Execute(Stmt stmt, LoxEnvironment environment)
    {
        LoxValue ret;
        bool ok = true;
        switch (stmt)
        {
            case Stmt.Print print:
                (ret, ok) = Evaluate(print.expression, environment);
                if(ok) Console.WriteLine(ret);
                break;
            case Stmt.Var varStmt:
                (_, ok) = ExecuteVar(varStmt, environment);
                break;
            case Stmt.Fun fun:
                (_, ok) = ExecuteFun(fun, environment);
                break;
            case Stmt.Block blockStmt:
                (_, ok) = ExecuteBlock(blockStmt, environment);
                break;
            case Stmt.If ifStmt:
                (_, ok) = ExecuteIf(ifStmt, environment);
                break;
            case Stmt.While whileStmt:
                (_, ok) = ExecuteWhile(whileStmt, environment);
                break;
            case Stmt.Expression expr:
                (_, ok) = Evaluate(expr.expression, environment);
                break;
        }

        return ok;
    }

    public static (LoxValue, bool) ExecuteVar(Stmt.Var varStmt, LoxEnvironment environment)
    {
        var value = LoxValue.Nil;
        if (varStmt.initializer is not null)
        {
            (value, var ok) = Evaluate(varStmt.initializer, environment);
            if (!ok) return (LoxValue.Nil, false);
        }
        environment.Define(varStmt.name, value);
        return (value, true);
    }

    public static (LoxValue, bool) ExecuteFun(Stmt.Fun fun, LoxEnvironment environment)
    {
        
        string funName = fun.name.Lexeme;
        var call = new LoxCall(
            $"<fn {funName}>",
            (args) => {
                //define arguments in a function-local environment, child of the current environment (presumably global, but it will always be the enclosing one)
                //if we used the environment from a call argument, we would run within the caller's scope, instead of the funcion's enclosing scope
                var funEnv = new LoxEnvironment(environment);
                foreach (var (i, funArg) in fun.args.Index())
                {
                    funEnv.Define(funArg.Lexeme, args[i]);
                }
                
                //execute the body with that environment
                return ExecuteBlock(fun.body, funEnv);
            }, fun.args.Count);

        
        environment.Define(funName, call);
        return (call, true);

    }
    
    public static (LoxValue, bool) ExecuteBlock(Stmt.Block blockSmt, LoxEnvironment environment)
    {
        var localEnv = new LoxEnvironment(environment);
        LoxValue ret = LoxValue.Nil;
        bool ok = true;
        foreach (var stmt in blockSmt.statements)
        {
            ok = Execute(stmt, localEnv);
            if (!ok) break;
        }

        return (ret, ok);
    }
    
    public static (LoxValue, bool) ExecuteIf(Stmt.If ifSmt, LoxEnvironment environment)
    {
        var (cond, ok) = Evaluate(ifSmt.condition, environment);
        if (!ok) return (LoxValue.Nil, false);
        if (cond.AsBool())
        {
            ok = Execute(ifSmt.then, environment);
        }
        else
        {
            ok = Execute(ifSmt.elseBranch!, environment);
        }

        return (LoxValue.Nil, ok);
    }
    
    public static (LoxValue, bool) ExecuteWhile(Stmt.While whileStmt, LoxEnvironment environment)
    {
        var (cond, ok) = Evaluate(whileStmt.condition, environment);
        if (!ok) return (LoxValue.Nil, false);
        while (cond.AsBool())
        {
            ok = Execute(whileStmt.body, environment);
            if (!ok) return (LoxValue.Nil, false);
            
            (cond, ok) = Evaluate(whileStmt.condition, environment);
            if (!ok) return (LoxValue.Nil, false);
        }

        return (LoxValue.Nil, true);
    }
    
    public static (LoxValue, bool) Evaluate(Expr expression, LoxEnvironment environment) => expression switch
    {
        Variable varExp => EvaluateVariableAccess(varExp, environment),
        Assign assignExp => EvaluateAssign(assignExp, environment),
        Logical logical => EvaluateLogical(logical, environment),
        Call call => EvaluateCall(call, environment),
        
        Literal lit => (LoxValue.FromValue(lit.value), true),
        Grouping { expr: var expr } => Evaluate(expr, environment),
        Unary un => EvaluateUnary(un.Operator, un.right, environment),
        Binary bin => EvaluateBinary(bin.left, bin.Operator, bin.right, environment),
        _ => throw new ArgumentOutOfRangeException(nameof(expression), expression, null)
    };
    private static (LoxValue, bool) EvaluateVariableAccess(Variable expr, LoxEnvironment environment)
    {
        var ok = environment.TryGet(expr.name, out var val);
        if (!ok)
        {
            LogError(expr.name.Line, $"Undefined variable '{expr.name.Lexeme}'.");
        }
        return (val, ok);
    }

    private static (LoxValue, bool) EvaluateAssign(Assign expr, LoxEnvironment environment)
    {
        var (val, ok) = Evaluate(expr.value, environment);
        if (!ok) return (LoxValue.Nil, false);
        
        ok = environment.Assign(expr.name, val);
        return (val, ok);
    }

    private static (LoxValue, bool) EvaluateLogical(Logical logical, LoxEnvironment environment)
    {
        var (left, ok) = Evaluate(logical.left, environment);
        if (!ok) return (LoxValue.Nil, false);

        if (left.AsBool())
        {
            if (logical.Operator.Type == TokenType.Or)
            {
                return (left, true);
            }
        }
        else
        {
            if (logical.Operator.Type == TokenType.And)
            {
                return (left, true);
            }
        }
        return Evaluate(logical.right, environment);
    }

    private static (LoxValue, bool) EvaluateCall(Call call, LoxEnvironment environment)
    {
        var (callee, ok) = Evaluate(call.callee, environment);
        if (!ok) return (LoxValue.Nil, false);

        if (!callee.IsCallable())
        {
            LogError(call.paren.Line, "Can only call functions and classes.");
            return  (LoxValue.Nil, false);
        }

        LoxCall loxCall = callee.AsCall();
        if (call.arguments.Count != loxCall.Arity)
        {
            LogError(call.paren.Line, $"Expected {loxCall.Arity} arguments but got {call.arguments.Count}.");
            return  (LoxValue.Nil, false);
        }

        List<LoxValue> args = new List<LoxValue>(capacity: call.arguments.Count);
        foreach (var callArg in call.arguments)
        {
            (var arg, ok) = Evaluate(callArg, environment);
            if (!ok) return (LoxValue.Nil, false);
            args.Add(arg);
        }

        return loxCall.Call(args);
    }
    
    private static (LoxValue, bool) EvaluateUnary(Token oper, Expr right, LoxEnvironment environment)
    {
        var (val, ok) = Evaluate(right, environment);
        if (!ok) return (LoxValue.Nil, false);

        switch (oper.Type)
        {
            case TokenType.Bang:
                return (!val.AsBool(), true);
            case TokenType.Minus:
                if (val.Type != LoxType.Number)
                {
                    LogError(oper.Line, "Operand must be a number.");
                    return (LoxValue.Nil, false);
                }
                return (-val.AsDouble(), true);
            default:
                return (LoxValue.Nil, false);
        }
    }

    private static (LoxValue, bool) EvaluateBinary(Expr left, Token oper, Expr right, LoxEnvironment environment)
    {
        var (v1, ok) = Evaluate(left, environment);
        if (!ok) return (LoxValue.Nil, false);
        
        (var v2, ok) = Evaluate(right, environment);
        if (!ok) return (LoxValue.Nil, false);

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
        return (LoxValue.Nil, false);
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

    private static LoxEnvironment InitGlobalEnvironment()
    {
        LoxEnvironment env = new();

        LoadNativeFunctions(env);

        return env;
    }

    private static void LoadNativeFunctions(LoxEnvironment env)
    {
        env.Define("clock", new LoxCall(
            "<native fn>", 
            (_) => (DateTimeOffset.Now.ToUnixTimeSeconds(), true),
            0));
        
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

    public static readonly LoxValue Nil = new LoxValue(LoxType.Nil, null);

    public static LoxValue FromValue<T>(T value) => value switch
    {
        null => LoxValue.Nil,
        double => new(LoxType.Number, value),
        int => new(LoxType.Number, value),
        string => new(LoxType.String, value),
        bool => new(LoxType.Boolean, value),
        LoxCall => new(LoxType.Function, value),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static implicit operator LoxValue(double val) => FromValue(val);
    public static implicit operator LoxValue(string val) => FromValue(val);
    public static implicit operator LoxValue(bool val) => FromValue(val);
    public static implicit operator LoxValue(LoxCall val) => FromValue(val);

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
    
    public LoxCall AsCall()
    {
        if (Type == LoxType.Function)
        {
            return (LoxCall)Value!;
        }

        throw new Exception("Not a call");
    }

    public override string ToString()
    {
        return Type switch
        {
            LoxType.Nil => "nil",
            LoxType.Boolean => AsBool() ? "true" : "false",
            LoxType.Number => $"{AsDouble()}",
            LoxType.String => AsString(),
            LoxType.Function => ((LoxCall)Value!).Name,
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    public bool IsCallable()
    {
        //classes will be callable too
        return Type == LoxType.Function;
    }

}

public class LoxCall
{
    public string Name { get; set; }
    public Func<List<LoxValue>, (LoxValue, bool)> Call { get; set; }
    public int Arity { get; set; }

    public LoxCall(string name, Func<List<LoxValue>, (LoxValue, bool)> fun, int arity)
    {
        Name = name;
        Arity = arity;
        Call = fun;
    }
    public LoxCall(string name, Func<List<LoxValue>, bool> fun, int arity)
    {
        Name = name;
        Arity = arity;
        Call = (args) => { 
            var ok = fun(args);
            return (LoxValue.Nil, ok);
        };
    }

}

public enum LoxType : byte
{
    Nil, Boolean, Number, String, Function,
}

public class LoxEnvironment
{
    private Dictionary<string, LoxValue> _memory;
    private LoxEnvironment? _parent = null;

    public LoxEnvironment()
    {
        _memory = new();
    }
    public LoxEnvironment(LoxEnvironment parent)
    {
        _memory = new();
        _parent = parent;
    }

    public void Define(string name, LoxValue value)
    {
        _memory[name] = value;
    }

    public bool TryGet(Token token, out LoxValue value)
    {
        if (token.Type != TokenType.Identifier)
        {
            value = LoxValue.Nil;
            return false;
        }
        return TryGet(token.Lexeme, out value!);
    }
    public bool TryGet(string name, out LoxValue value)
    {
        if (_memory.TryGetValue(name, out value!))
        {
            return true;
        }

        if (_parent is not null)
        {
            return _parent.TryGet(name, out value);
        }

        return false;
    }

    public bool Assign(Token token, LoxValue value)
    {
        if (token.Type != TokenType.Identifier)
        {
            return false;
        }
        return Assign(token.Lexeme, value);
    }
    public bool Assign(string name, LoxValue value)
    {
        if (_memory.ContainsKey(name))
        {
            _memory[name] = value;
            return true;
        }

        if (_parent is not null)
        {
            return _parent.Assign(name, value);
        }

        return false;
    }
}