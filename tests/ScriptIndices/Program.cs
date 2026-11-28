using Underanalyzer.Decompiler;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

if (args.Length is < 1 or > 2)
    throw new ArgumentException("Usage: ScriptIndices STOCK_DATA_WIN [NEW_OUTPUT_WIN]");

const string parent = "gml_GlobalScript_deserialise_eventline_progress";
const string helper = "gml_Script_vsml_script_indices_probe";
const string tween = "gml_Script_TGMX_TweenPreprocess";

using var input = File.OpenRead(args[0]);
var data = UndertaleIO.Read(input);
var code = data.Code.Single(entry => entry.Name.Content == parent);
var original = new DecompileContext(new GlobalDecompileContext(data), code, new DecompileSettings()).DecompileToString();
var originalCode = data.Code.ToArray();
var originalScripts = data.Scripts.ToArray();
int common = 0;
while (common < originalScripts.Length && common < originalCode.Length &&
       originalScripts[common]?.Code == originalCode[common])
    common++;
if (data.Code.IndexOf(code) >= common || data.Code.IndexOf(data.Code.Single(entry => entry.Name.Content == tween)) >= common)
    throw new InvalidOperationException("Use stock vivid/stasis 6.2.2.2 data with matching CODE and SCPT indices.");

var add = new CodeImportGroup(data);
add.QueueReplace(code, original + "\nfunction vsml_script_indices_probe() { static seed = 42; return seed; }\n");
Import(add);
var child = data.Code.Single(entry => entry.Name.Content == helper);
if (data.Code.IndexOf(child) >= common || child.ParentEntry != code)
    throw new InvalidOperationException("The import did not add the probe child inside the aligned prefix.");
AssertPrefix(data, common + 1);
if (!data.Code.Where(entry => entry != child).SequenceEqual(originalCode) ||
    !data.Scripts.Where(entry => entry?.Code != child).SequenceEqual(originalScripts))
    throw new InvalidOperationException("The import changed the order of existing entries.");

if (args.Length == 2)
{
    using (var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write))
        UndertaleIO.Write(output, data);
    using var saved = File.OpenRead(args[1]);
    AssertPrefix(UndertaleIO.Read(saved), common + 1);
}

var remove = new CodeImportGroup(data);
remove.QueueReplace(code, original);
Import(remove);
AssertPrefix(data, common);
if (!data.Code.SequenceEqual(originalCode) || !data.Scripts.SequenceEqual(originalScripts))
    throw new InvalidOperationException("Removing the probe child did not restore the original entry order.");
Console.WriteLine($"PASS: inserted and removed a child script while preserving {common} matching CODE/SCPT slots.");

static void AssertPrefix(UndertaleData data, int count)
{
    for (int i = 0; i < count; i++)
        if (data.Scripts[i]?.Code != data.Code[i])
            throw new InvalidOperationException($"CODE/SCPT mismatch at {i}: {data.Code[i]?.Name?.Content} vs {data.Scripts[i]?.Code?.Name?.Content}.");
}

static void Import(CodeImportGroup group)
{
    var result = group.Import();
    if (!result.Successful)
        throw new InvalidOperationException(result.PrintAllErrors(false));
}
