using Underanalyzer.Decompiler;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;
using vividstasisModLoader;

const string entry = "gml_Script_patch_probe";
using var data = UndertaleData.CreateNew();
var code = UndertaleCode.CreateEmptyEntry(data, entry);
var seed = new CodeImportGroup(data);
seed.QueueReplace(code, "global.first = 10; global.second = 10;");
seed.Import();

var root = Directory.CreateTempSubdirectory("vsml-codepatches-");
try
{
    var a = root.CreateSubdirectory("a").FullName;
    var b = root.CreateSubdirectory("b").FullName;
    var c = root.CreateSubdirectory("final-only").FullName;
    var first = new CodePatcher(data, a);
    var second = new CodePatcher(data, b);
    var last = new CodePatcher(data, c);
    var normal = Path.Combine(a, "codepatches.json");
    var final = Path.Combine(c, "codepatches.final.json");
    File.WriteAllText(normal, """
        [{"Entry":"gml_Script_patch_probe","Type":1,"Find":"10","Value":"20","ExpectedMatches":2}]
        """);
    File.WriteAllText(Path.Combine(b, "codepatches.json"), """
        [{"Entry":"gml_Script_patch_probe","Type":0,"Find":"20","Value":"30"},
         {"Entry":"gml_Script_patch_probe","Type":1,"Find":"absent","Value":"ignored"}]
        """);
    File.WriteAllText(Path.Combine(a, "codepatches.final.json"), """
        [{"Entry":"gml_Script_patch_probe","Type":0,"Find":"30","Value":"40","ExpectedMatches":1},
         {"Entry":"gml_Script_patch_probe","Type":1,"Find":"40","Value":"50","ExpectedMatches":1}]
        """);
    Directory.CreateDirectory(Path.Combine(c, "codepatches"));
    File.WriteAllText(Path.Combine(c, "codepatches", "tail.gml"), "\nglobal.tail = 60;");
    File.WriteAllText(final, """
        [{"Entry":"gml_Script_patch_probe","Type":0,"Find":"50","Value":"70","ExpectedMatches":1},
         {"Entry":"gml_Script_patch_probe","Type":3,"ExternalFile":"tail.gml","ExpectedMatches":1},
         {"Entry":"gml_Script_patch_probe","Type":0,"Find":"absent","Value":"ignored","ExpectedMatches":0}]
        """);

    if (first.GetCodeFileCount() != 2 || last.Exist() || !last.HasFinalPatches() || last.GetCodeFileCount() != 1)
        throw new Exception("Incorrect manifest discovery.");

    CodePatcher[] patchers = [first, second, last];
    foreach (var patcher in patchers) patcher.Execute();
    RequireCode("global.first = 30", "global.second = 10");
    // The final pass must not import replacement files or repeat the normal manifest.
    var codes = Directory.CreateDirectory(Path.Combine(a, "codes"));
    File.WriteAllText(Path.Combine(codes.FullName, entry + ".gml"), "global.first = 99;");
    foreach (var patcher in patchers) patcher.ExecuteFinal();
    codes.Delete(recursive: true);
    RequireCode("global.first = 70", "global.second = 10", "global.tail = 60");

    File.WriteAllText(normal, """
        [{"Entry":"gml_Script_patch_probe","Type":1,"Find":"global.","Value":"ignored","ExpectedMatches":1}]
        """);
    Reject(first.Execute, normal, entry, "expected 1", "found 3");
    File.WriteAllText(final, """
        [{"Entry":"gml_Script_patch_probe","Type":0,"Find":"global.","Value":"ignored","ExpectedMatches":0}]
        """);
    Reject(last.ExecuteFinal, final, entry, "expected 0", "found 3");
    File.WriteAllText(final, """
        [{"Entry":"gml_Script_patch_probe","Type":2,"Function":"missing","Value":"ignored","ExpectedMatches":1}]
        """);
    Reject(last.ExecuteFinal, final, entry, "expected 1", "found 0");
    File.WriteAllText(final, """
        [{"Entry":"gml_Script_patch_probe","Type":1,"Find":"10","ExpectedMatches":-1}]
        """);
    Reject(last.ExecuteFinal, final, entry, "ExpectedMatches");
    File.WriteAllText(final, """
        [{"Entry":"missing_entry","Type":2,"Value":"ignored"}]
        """);
    Reject(last.ExecuteFinal, final, "missing_entry");
    File.WriteAllText(final, """
        [{"Entry":"gml_Script_patch_probe","Type":3,"Value":"\nif ("}]
        """);
    Reject(last.ExecuteFinal, final, entry);
    Console.WriteLine("PASS: final code patches and match assertions.");
}
finally
{
    root.Delete(recursive: true);
}

void RequireCode(params string[] statements)
{
    var text = new DecompileContext(new GlobalDecompileContext(data), code).DecompileToString();
    foreach (var statement in statements)
        if (!text.Contains(statement, StringComparison.Ordinal))
            throw new Exception($"Missing '{statement}' in: {text}");
}

static void Reject(Action apply, params string[] diagnostics)
{
    try { apply(); }
    catch (InvalidDataException error)
    {
        foreach (var expected in diagnostics)
            if (!error.Message.Contains(expected, StringComparison.Ordinal))
                throw new Exception($"Missing diagnostic '{expected}'", error);
        return;
    }
    throw new Exception("Invalid patch succeeded.");
}
