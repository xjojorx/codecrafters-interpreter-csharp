using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;

namespace codecrafters.interpreter;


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

        var (res, lRes) = Interpreter.Evaluate(exp, new LoxEnvironment(), new());
        if(lRes == LoxResult.Fail)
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
        
        // Console.WriteLine("tokens:");
        // foreach (var token in tokens)
        // {
        //     Console.WriteLine(token.ToString());
        // }

        (var exp, ok) = Parser.Parse(CollectionsMarshal.AsSpan(tokens));
        if (!ok)
        {
            Environment.Exit(65);
        }

        var (table, resOk) = Resolver.Resolve(exp);
        if(resOk != ResolutionResult.Ok) {
            Environment.Exit(65);
        }

        var exitCode = Interpreter.Interpret(exp, table);
        Environment.Exit(exitCode);
    }

}
