

namespace codecrafters.interpreter;

using LoxScope = Dictionary<string, bool>;
using DistanceTable = Dictionary<Expr, int>;

public static class Resolver
{

    public static (DistanceTable, ResolutionResult) Resolve(List<Stmt> statements)
    {
        var table = new DistanceTable();
        var currentFun = FunctionType.None;

        var scopes = new Stack<LoxScope>();
        //NOTE: The book does not include the global scope in the stack, since the global environment is separate from the general environment tree. 
        // In this implementation I am not making it a special case for simplicity since there does not seem to be a reason not to, so variables have to be included in the jump table.
        var globalEnv = Interpreter.InitGlobalEnvironment();
        LoxScope scope = globalEnv.ListDefinitions().ToDictionary(k => k, _ => true);
        scopes.Push(scope);

        var ok = Resolve(statements, scopes, table, currentFun);

        return (table, ok);
    }

    public static ResolutionResult Resolve(List<Stmt> statements, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun)
    {
        var ok = ResolutionResult.Ok;
        foreach (var statement in statements)
        {
            ok &= Resolve(statement, scopes, table, currFun);
            // if (res == ResolutionResult.Fail) return ResolutionResult.Fail;
        }

        return ok;
    }

    private static ResolutionResult Resolve(Stmt statement, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) => statement switch
    {
        Stmt.Block block => ResolveBlock(block, scopes, table, currFun),
        Stmt.Var varStmt => ResolveVar(varStmt, scopes, table, currFun),
        Stmt.Fun fun => ResolveFun(fun, scopes, table, currFun),
        Stmt.Expression exp => ResolveExpr(exp.expression, scopes, table, currFun),
        Stmt.If stmt => ResolveIf(stmt, scopes, table, currFun),
        Stmt.Print stmt => ResolveExpr(stmt.expression, scopes, table, currFun),
        Stmt.Return {expression: not null} ret => ResolveExpr(ret.expression, scopes, table, currFun),
        Stmt.While stmt => ResolveWhile(stmt, scopes, table, currFun),
        Stmt.Return ret => ResolveReturn(ret, scopes, table, currFun),

        //nothing to do/analyze on other statement types
        _ => ResolutionResult.Ok,
    };

    private static ResolutionResult ResolveBlock(Stmt.Block block, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun)
    {
        scopes.Push(new LoxScope());

        var blockRes = Resolve(block.statements, scopes, table, currFun);

        scopes.Pop();

        return blockRes;
    }

    private static ResolutionResult ResolveVar(Stmt.Var stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun)
    {
        var ok = Declare(stmt.name, scopes, table, currFun);
        if(stmt.initializer is not null){
            ok &= ResolveExpr(stmt.initializer, scopes, table, currFun);
        }
        ok &= Define(stmt.name, scopes, table, currFun);

        return ok;
    }   
    private static ResolutionResult ResolveFun(Stmt.Fun stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var ok = Declare(stmt.name, scopes, table, currFun);
        ok &= Define(stmt.name, scopes, table, currFun);

        ok &= ResolveFunction(stmt, scopes, table, currFun);

        return ok;
    }
    private static ResolutionResult ResolveFunction(Stmt.Fun stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var ok = ResolutionResult.Ok;

        var enclosing = currFun;
        currFun = FunctionType.Function;
        scopes.Push(new());
        foreach(var arg in stmt.args) {
            ok &= Declare(arg, scopes, table, currFun);
            ok &= Define(arg, scopes, table, currFun);
        }
        ok &= Resolve(stmt.body.statements, scopes, table, currFun);
        scopes.Pop();
        currFun = enclosing;

        return ok;
    }

    private static ResolutionResult ResolveIf(Stmt.If stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var ok = ResolveExpr(stmt.condition, scopes, table, currFun);
        ok &= Resolve(stmt.then, scopes, table, currFun);
        if(stmt.elseBranch is not null) {
            ok &= Resolve(stmt.elseBranch, scopes, table, currFun);
        }
        return ok;
    }
    private static ResolutionResult ResolveWhile(Stmt.While stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var ok = ResolveExpr(stmt.condition, scopes, table, currFun);
        ok &= Resolve(stmt.body, scopes, table, currFun);
        return ok;
    }
    private static ResolutionResult ResolveReturn(Stmt.Return stmt, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        if(currFun == FunctionType.None) {
            //this could mean "end the program tho", but those aren't Lox's semantics
            LogError(stmt.keyword.Line, "Can't return from top-level code.");
            return ResolutionResult.Fail;
        }
        return ResolutionResult.Ok;
    }


    private static ResolutionResult ResolveExpr(Expr expr, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) => expr switch 
    {
        Variable varExp => ResolveVariable(varExp, scopes, table, currFun),
        Assign assExp => ResolveAssign(assExp, scopes, table, currFun),
        Binary (var l, _, var r) => ResolveExpr(l, scopes, table, currFun) & ResolveExpr(r, scopes, table, currFun),
        Call call => ResolveCall(call, scopes, table, currFun),
        Grouping grp => ResolveExpr(grp.expr, scopes, table, currFun),
        Logical (var l, _, var r) => ResolveExpr(l, scopes, table, currFun) & ResolveExpr(r, scopes, table, currFun),
        Unary un => ResolveExpr(un.right, scopes, table, currFun),
        _ => ResolutionResult.Ok,
    };
    private static ResolutionResult ResolveVariable(Variable expr, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun){
        ResolutionResult ok = ResolutionResult.Ok;
        if(scopes.TryPeek(out var scope) 
                && scope.TryGetValue(expr.name.Lexeme, out var val) 
                && !val
          ) {
            
            //it is declared, but not yet defined
            LogError(expr.name.Line, "Can't read local variable in its own initializer.");
            ok = ResolutionResult.Fail;
        }
        return ok & ResolveLocal(expr, expr.name, scopes, table, currFun);
    }
    private static ResolutionResult ResolveAssign(Assign ass, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var res = ResolveExpr(ass.value, scopes, table, currFun);

        return res & ResolveLocal(ass, ass.name, scopes, table, currFun);
    }
    private static ResolutionResult ResolveCall(Call call, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        var ok = ResolveExpr(call.callee, scopes, table, currFun);

        foreach(var arg in call.arguments){
            ok &= ResolveExpr(arg, scopes, table, currFun);
        }
        
        return ok;
    }

    private static ResolutionResult ResolveLocal(Expr expr, Token name, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        int i = 0;
        foreach (var scope in scopes)
        {
            if(scope.ContainsKey(name.Lexeme)) {
                table[expr] = i;
                return ResolutionResult.Ok;
            }
            i++;
        }
        return ResolutionResult.Ok;
    }


    private static ResolutionResult Declare(Token name, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        if(!scopes.TryPeek(out var scope)) {
                //no scope -> global -> ok (?)
                return ResolutionResult.Ok;
        }

        var ok = ResolutionResult.Ok;
        if(scope.ContainsKey(name.Lexeme)) {
            //allow for shadowing only in the global scope
            // if(scopes.Count > 1) {
            //     LogError(name.Line, "Already a variable with this name in this scope"); 
            //     ok = ResolutionResult.Fail;
            // }
            if (scopes.Count == 1)
            {
                return ResolutionResult.Ok;
            }
            else
            {
                LogError(name.Line, "Already a variable with this name in this scope"); 
                ok = ResolutionResult.Fail;
                
            }
        }

        scope[name.Lexeme] = false;

        return ok;
    }
    private static ResolutionResult Define(Token name, Stack<LoxScope> scopes, DistanceTable table, FunctionType currFun) {
        if(!scopes.TryPeek(out var scope)) {
            //no scope -> global -> ok (?)
            return ResolutionResult.Ok;
        }

        scope[name.Lexeme] = true;

        return ResolutionResult.Ok;
    }




    private static void LogError(int line, string msg)
    {
        Console.Error.WriteLine($"[line {line}] Error: {msg}");
    }
}

[Flags]
public enum ResolutionResult: byte
{
    Fail = 0, 
    Ok   = 1,
}


public enum FunctionType: byte {
    None,
    Function,
}


