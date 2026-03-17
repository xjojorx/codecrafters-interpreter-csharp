using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Xml;

namespace codecrafters.interpreter;

internal class Program
{
    private static void Main(string[] args)
    {
        // Console.WriteLine(Unsafe.SizeOf<Token>());
        // return;

        switch(args) {
            case ["tokenize"]:
            {
                Console.Error.WriteLine("Usage: ./your_program.sh tokenize <filename>");
                Environment.Exit(1);
            } break;
            case ["tokenize", var filename, ..]:
            {
                Commands.TokenizeFile(filename);
            } break;
            case ["parse"]:
            {
                Console.Error.WriteLine("Usage: ./your_program.sh parse <filename>");
                Environment.Exit(1);
            } break;
            case ["parse", var filename, ..]:
            {
                Commands.ParseFile(filename);
            } break;
            case ["evaluate"]:
            {
                Console.Error.WriteLine("Usage: ./your_program.sh evaluate <filename>");
                Environment.Exit(1);
            } break;
            case ["evaluate", var filename, ..]:
            {
                Commands.EvaluateFile(filename);
            } break;
            case ["run"]:
            {
                Console.Error.WriteLine("Usage: ./your_program.sh run <filename>");
                Environment.Exit(1);
            } break;
            case ["run", var filename, ..]:
            {
                Commands.Run(filename);
            } break;
            case [var command, ..]:
            {
                Console.Error.WriteLine($"Unknown command: {command}");
                Environment.Exit(1);
            } break;
            default:
                Console.Error.WriteLine("Usage: ./your_program.sh <subcommand>");
                Environment.Exit(1);
                break;
                
        }


    }
}
