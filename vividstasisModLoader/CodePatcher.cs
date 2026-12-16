using System.Text.Json;
using System.Text.RegularExpressions;
using Underanalyzer.Decompiler;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

namespace vividstasisModLoader;

public class CodePatcher(UndertaleData data, string modDir)
{
    private readonly string _patchFilePath = Path.Combine(modDir, "codepatches.json");
    private readonly string _finalPatchFilePath = Path.Combine(modDir, "codepatches.final.json");
    private readonly string _codeReplacePath = Path.Combine(modDir, "codes");
    private readonly string _codePatchesPath = Path.Combine(modDir, "codepatches");
    private GlobalDecompileContext? _globalDecompileContext;
    private readonly HashSet<string> _replacedEntries = [];

    const string objectPrefix = "gml_Object_";

    public int GetCodeFileCount()
    {
        int count = 0;
        if (Directory.Exists(_codeReplacePath))
            count += Directory.GetFiles(_codeReplacePath, "*.gml").Length;
        if (File.Exists(_patchFilePath))
            count++;
        if (HasFinalPatches())
            count++;
        return count;
    }

    public bool HasFinalPatches() => File.Exists(_finalPatchFilePath);

    public bool Exist()
    {
        return Directory.Exists(_codeReplacePath) || File.Exists(_patchFilePath);
    }

    public HashSet<string> GetReplacedEntries() => _replacedEntries;

    public void Execute()
    {
        if (!Exist()) return;

        if (Directory.Exists(_codeReplacePath))
        {
            const int batchSize = 64;
            var pendingFiles = Directory.GetFiles(_codeReplacePath, "*.gml").OrderBy(f => f).ToList();
            var batch = new CodeImportGroup(data) { AutoCreateAssets = true };
            var batchCount = 0;

            foreach (var file in pendingFiles)
            {
                var code = File.ReadAllText(file);
                var codeName = Path.GetFileNameWithoutExtension(file);
                ConsoleOutput.PrintInfo($"处理代码文件: {codeName}", $"Processing code file: {codeName}");
                // replaceGroup.QueueReplace(codeName, code);
                var manualLink = false;
                if (codeName.StartsWith(objectPrefix, StringComparison.Ordinal))
                {
                    var lastUnderscore = codeName.LastIndexOf('_');
                    var secondLastUnderscore = codeName.LastIndexOf('_', lastUnderscore - 1);
                    // 调试时可在此观察下划线分割位置。
                    if (lastUnderscore <= 0 || secondLastUnderscore <= 0)
                    {
                        ConsoleOutput.PrintError($"无法解析对象代码条目名：\"{codeName}\"。", $"Failed to parse object code entry name: \"{codeName}\".");
                        continue;
                    }

                    // Extract object name, event type, and event subtype
                    var objectName = codeName.AsSpan(new Range(objectPrefix.Length, secondLastUnderscore));
                    var eventType = codeName.AsSpan(new Range(secondLastUnderscore + 1, lastUnderscore));
                    ConsoleOutput.PrintInfo($"对象名与事件类型：{objectName.ToString()} / {eventType.ToString()}", $"Object and event type: {objectName.ToString()} / {eventType.ToString()}");
                    if (!uint.TryParse(codeName.AsSpan(lastUnderscore + 1), out var eventSubtype))
                    {
                        // No number at the end of the name; parse it out as best as possible (may technically be ambiguous sometimes...).
                        // It should be a collision event, though.
                        manualLink = true;
                        var nameAfterPrefix = codeName.AsSpan(objectPrefix.Length);
                        const string collisionSeparator = "_Collision_";
                        var collisionSeparatorPos = nameAfterPrefix.LastIndexOf(collisionSeparator);
                        if (collisionSeparatorPos != -1)
                        {
                            // Split out the actual object name and the collision subtype
                            objectName = nameAfterPrefix[0..collisionSeparatorPos];
                            var collisionSubtype = nameAfterPrefix[(collisionSeparatorPos + collisionSeparator.Length)..];


                            // GameMaker 2.3+ uses the object name for the collision subtype
                            var objectIndex = data.GameObjects.IndexOfName(collisionSubtype);
                            if (objectIndex >= 0)
                            {
                                // Object already exists; use its ID as a subtype
                                eventSubtype = (uint)objectIndex;
                            }
                            else
                            {
                                // Need to create a new object
                                eventSubtype = (uint)data.GameObjects.Count;
                                data.GameObjects.Add(new UndertaleGameObject
                                {
                                    Name = data.Strings.MakeString(collisionSubtype.ToString())
                                });
                            }
                        }
                        else
                        {
                            ConsoleOutput.PrintError($"无法解析事件类型和子类型：\"{codeName}\"。", $"Failed to parse event type and subtype for \"{codeName}\".");
                            continue;
                        }
                    }

                    // If manually linking, do so
                    if (!manualLink)
                    {
                        batch.QueueReplace(codeName, code);
                        _replacedEntries.Add(codeName);
                        batchCount++;
                        if (batchCount >= batchSize)
                        {
                            var _result = batch.Import();
                            if (!_result.Successful)
                            {
                                ConsoleOutput.PrintError("代码导入失败。", "Code import unsuccessful.");
                                ConsoleOutput.PrintError(_result.PrintAllErrors(false), _result.PrintAllErrors(false));
                            }
                            batch = new CodeImportGroup(data) { AutoCreateAssets = true };
                            batchCount = 0;
                        }
                        continue;
                    }
                    ;
                    // Create new object if necessary
                    var obj = data.GameObjects.ByName(objectName);
                    if (obj is null)
                    {
                        obj = new UndertaleGameObject
                        {
                            Name = data.Strings.MakeString(objectName.ToString())
                        };
                        data.GameObjects.Add(obj);
                    }


                    // Link to object's event with a blank code entry
                    var manualCode = UndertaleCode.CreateEmptyEntry(data, codeName);
                    CodeImportGroup.LinkEvent(obj, manualCode, EventType.Collision, eventSubtype, batch.MainThreadAction);
                    // Perform code import using manual code entry
                    batch.QueueReplace(manualCode, code);
                    _replacedEntries.Add(codeName);
                    batchCount++;
                    if (batchCount >= batchSize)
                    {
                        var _manualResult = batch.Import();
                        if (!_manualResult.Successful)
                        {
                            ConsoleOutput.PrintError("代码导入失败。", "Code import unsuccessful.");
                            ConsoleOutput.PrintError(_manualResult.PrintAllErrors(false), _manualResult.PrintAllErrors(false));
                        }
                        batch = new CodeImportGroup(data) { AutoCreateAssets = true };
                        batchCount = 0;
                    }
                }
                else
                {
                    batch.QueueReplace(codeName, code);
                    _replacedEntries.Add(codeName);
                    batchCount++;
                    if (batchCount >= batchSize)
                    {
                        var _elseResult = batch.Import();
                        if (!_elseResult.Successful)
                        {
                            ConsoleOutput.PrintError("代码导入失败。", "Code import unsuccessful.");
                            ConsoleOutput.PrintError(_elseResult.PrintAllErrors(false), _elseResult.PrintAllErrors(false));
                        }
                        batch = new CodeImportGroup(data) { AutoCreateAssets = true };
                        batchCount = 0;
                    }
                }
            }
            if (batchCount > 0)
            {
                var finalResult = batch.Import();
                if (!finalResult.Successful)
                {
                    ConsoleOutput.PrintError("代码导入失败。", "Code import unsuccessful.");
                    ConsoleOutput.PrintError(finalResult.PrintAllErrors(false), finalResult.PrintAllErrors(false));
                }
            }
        }
        ApplyPatchFile(_patchFilePath, final: false);
    }

    public void ExecuteFinal() => ApplyPatchFile(_finalPatchFilePath, final: true);

    private void ApplyPatchFile(string path, bool final)
    {
        if (!File.Exists(path)) return;

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var patches = new List<CodePatch>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            var entry = ReadString(element, "Entry");
            int? expected = null;
            if (element.TryGetProperty("ExpectedMatches", out var value))
            {
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var count) || count < 0)
                    throw new InvalidDataException($"{path}: {entry}: ExpectedMatches must be a non-negative integer.");
                expected = count;
            }

            patches.Add(new CodePatch
            {
                Entry = entry,
                Type = (PatchType)ReadInt(element, "Type"),
                Find = ReadString(element, "Find"),
                Value = ReadString(element, "Value"),
                ExternalFile = ReadString(element, "ExternalFile"),
                Function = ReadString(element, "Function"),
                ExpectedMatches = expected
            });
        }

        // A skipped manifest would also silently skip any later assertions.
        bool strict = final || patches.Any(p => p.ExpectedMatches.HasValue);
        var group = new CodeImportGroup(data) { AutoCreateAssets = true };
        _globalDecompileContext = new GlobalDecompileContext(data);
        var cachedCodes = new Dictionary<string, string>();
        foreach (var patch in patches)
        {
            var code = data.Code.ByName(patch.Entry);
            if (code is null)
            {
                if (strict)
                    throw new InvalidDataException($"{path}: Code entry '{patch.Entry}' does not exist.");
                ConsoleOutput.PrintWarning($"条目 {patch.Entry} 不存在。", $"Entry {patch.Entry} doesn't exist.");
                return;
            }

            if (!cachedCodes.TryGetValue(patch.Entry, out var text))
                text = GetDecompiledText(code, strict ? path : null);

            if (patch.ExpectedMatches is int expected)
            {
                // ReplaceOnce still asserts the total number of candidates before the edit.
                int actual = CountMatches(text, patch, path);
                if (actual != expected)
                    throw new InvalidDataException($"{path}: {patch.Entry}: expected {expected} matches, found {actual}.");
            }

            if (!string.IsNullOrEmpty(patch.ExternalFile))
            {
                patch.Value = File.ReadAllText(CrossPlatformPath.Combine(_codePatchesPath, patch.ExternalFile));
            }

            switch (patch.Type)
            {
                case PatchType.Replace:
                    text = text.Replace(patch.Find, patch.Value);
                    break;
                case PatchType.ReplaceOnce:
                    text = text.ReplaceFirst(patch.Find, patch.Value);
                    break;
                case PatchType.InsertBefore:
                case PatchType.InsertAfter:
                    if (string.IsNullOrEmpty(patch.Function))
                    {
                        text = patch.Type == PatchType.InsertBefore ? patch.Value + text : text + patch.Value;
                    }
                    else
                    {
                        var updated = InsertCode(text, patch.Function, patch.Type, patch.Value);
                        if (patch.ExpectedMatches > 0 && updated == text)
                            throw new InvalidDataException($"{path}: {patch.Entry}: Cannot locate the body of '{patch.Function}'.");
                        text = updated;
                    }
                    break;
                default:
                    if (strict)
                        throw new InvalidDataException($"{path}: {patch.Entry}: Unknown patch type {(int)patch.Type}.");
                    break;
            }
            cachedCodes[patch.Entry] = text;
            group.QueueReplace(patch.Entry, text);
            _replacedEntries.Add(patch.Entry);
        }

        var result = group.Import(throwOnFailedCompile: false);
        if (!result.Successful)
            throw new InvalidDataException($"{path}: {result.PrintAllErrors(codeEntryNames: true)}");
    }

    private static int CountMatches(string text, CodePatch patch, string path)
    {
        if (patch.Type is PatchType.InsertBefore or PatchType.InsertAfter)
        {
            if (string.IsNullOrEmpty(patch.Function)) return 1;
            return Regex.Matches(text, FunctionPattern(patch.Function)).Count;
        }

        if (patch.Find.Length == 0)
            throw new InvalidDataException($"{path}: {patch.Entry}: ExpectedMatches requires a non-empty Find.");

        int count = 0;
        int start = 0;
        int index;
        while ((index = text.IndexOf(patch.Find, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start = index + patch.Find.Length;
        }
        return count;
    }

    public string GetDecompiledText(UndertaleCode code, string? strictPath = null)
    {
        if (code.ParentEntry is not null)
        {
            if (strictPath != null)
                throw new InvalidDataException($"{strictPath}: {code.Name.Content}: Target parent entry '{code.ParentEntry.Name.Content}' instead.");
            return $"// This code entry is a reference to an anonymous function within \"{code.ParentEntry.Name.Content}\", decompile that instead.";
        }
        try
        {
            _globalDecompileContext ??= new GlobalDecompileContext(data);
            return new DecompileContext(_globalDecompileContext, code).DecompileToString();
        }
        catch (Exception e)
        {
            if (strictPath != null)
                throw new InvalidDataException($"{strictPath}: Cannot decompile {code.Name.Content}: {e.Message}", e);
            return "/*\nDECOMPILER FAILED!\n\n" + e + "\n*/";
        }
    }

    public static string InsertCode(string gmlCode, string functionName, PatchType type, string codeToInsert)
    {
        if (!TryFindFunctionBounds(gmlCode, functionName, out var openingBraceIndex, out var closingBraceIndex))
        {
            return gmlCode;
        }

        // 根据插入位置处理
        switch (type)
        {
            case PatchType.InsertBefore:
                return InsertAtPosition(gmlCode, openingBraceIndex + 1, codeToInsert + "\n");
            case PatchType.InsertAfter:
                return InsertAtPosition(gmlCode, closingBraceIndex, "\n" + codeToInsert);
            default:
                throw new ArgumentException("Unknown patch type");
        }
    }

    private static string FunctionPattern(string functionName)
    {
        string namePattern = Regex.Escape(functionName).Replace(@"\.", @"[\.:]");
        return $@"\bfunction\s+{namePattern}\s*\(";
    }

    private static bool TryFindFunctionBounds(string gmlCode, string functionName, out int openingBraceIndex, out int closingBraceIndex)
    {
        openingBraceIndex = -1;
        closingBraceIndex = -1;

        var functionMatch = Regex.Match(gmlCode, FunctionPattern(functionName));
        if (!functionMatch.Success)
        {
            return false;
        }

        var openParenIndex = gmlCode.IndexOf('(', functionMatch.Index + functionMatch.Length - 1);
        if (openParenIndex == -1)
        {
            return false;
        }

        var closeParenIndex = FindMatchingParen(gmlCode, openParenIndex);
        if (closeParenIndex == -1)
        {
            return false;
        }

        var braceIndex = FindOpeningBrace(gmlCode, closeParenIndex + 1);
        if (braceIndex == -1)
        {
            return false;
        }

        var endBraceIndex = FindMatchingBrace(gmlCode, braceIndex);
        if (endBraceIndex == -1)
        {
            return false;
        }

        openingBraceIndex = braceIndex;
        closingBraceIndex = endBraceIndex;
        return true;
    }

    private static int FindMatchingParen(string code, int startIndex)
    {
        int depth = 1;
        bool inString = false;
        bool inComment = false;
        bool escapeNext = false;

        for (int i = startIndex + 1; i < code.Length; i++)
        {
            char c = code[i];

            if (escapeNext)
            {
                escapeNext = false;
                continue;
            }

            if (c == '"' && !inComment)
            {
                inString = !inString;
                continue;
            }

            if (!inString)
            {
                if (c == '/' && i < code.Length - 1)
                {
                    if (code[i + 1] == '/') inComment = true;
                    else if (code[i + 1] == '*') inComment = true;
                }
                else if (c == '\n' && inComment)
                {
                    inComment = false;
                }
                else if (c == '*' && i < code.Length - 1 && code[i + 1] == '/')
                {
                    inComment = false;
                    i++;
                }
            }

            if (inString || inComment)
            {
                if (c == '\\') escapeNext = true;
                continue;
            }

            if (c == '(') depth++;
            else if (c == ')') depth--;

            if (depth == 0) return i;
        }

        return -1;
    }

    private static int FindOpeningBrace(string code, int startIndex)
    {
        bool inString = false;
        bool inComment = false;
        bool escapeNext = false;

        for (int i = startIndex; i < code.Length; i++)
        {
            char c = code[i];

            if (escapeNext)
            {
                escapeNext = false;
                continue;
            }

            if (c == '"' && !inComment)
            {
                inString = !inString;
                continue;
            }

            if (!inString)
            {
                if (c == '/' && i < code.Length - 1)
                {
                    if (code[i + 1] == '/') inComment = true;
                    else if (code[i + 1] == '*') inComment = true;
                }
                else if (c == '\n' && inComment)
                {
                    inComment = false;
                }
                else if (c == '*' && i < code.Length - 1 && code[i + 1] == '/')
                {
                    inComment = false;
                    i++;
                }
            }

            if (inString || inComment)
            {
                if (c == '\\') escapeNext = true;
                continue;
            }

            if (c == '{') return i;
        }

        return -1;
    }
    private static int FindMatchingBrace(string code, int startIndex)
    {
        int depth = 1;
        bool inString = false;
        bool inComment = false;
        bool escapeNext = false;

        for (int i = startIndex + 1; i < code.Length; i++)
        {
            char c = code[i];
            char prev = i > 0 ? code[i - 1] : '\0';

            // 处理转义字符
            if (escapeNext)
            {
                escapeNext = false;
                continue;
            }

            // 处理字符串
            if (c == '"' && !inComment)
            {
                inString = !inString;
                continue;
            }

            // 处理注释
            if (!inString)
            {
                if (c == '/' && i < code.Length - 1)
                {
                    if (code[i + 1] == '/') inComment = true;
                    else if (code[i + 1] == '*') inComment = true;
                }
                else if (c == '\n' && inComment)
                {
                    inComment = false;
                }
                else if (c == '*' && i < code.Length - 1 && code[i + 1] == '/')
                {
                    inComment = false;
                    i++;// 跳过*/
                }
            }

            if (inString || inComment)
            {
                if (c == '\\') escapeNext = true;
                continue;
            }

            // 处理大括号
            if (c == '{') depth++;
            else if (c == '}') depth--;

            // 找到匹配的结束大括号
            if (depth == 0) return i;
        }

        return -1;// 未找到匹配的结束大括号
    }

    private static string ReadString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }

    private static int ReadInt(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : 0;
    }

    private static string InsertAtPosition(string code, int position, string insertCode)
    {
        // 获取当前行的缩进
        int lineStart = code.LastIndexOf('\n', position) + 1;
        string indent = GetIndent(code, lineStart, position);

        // 格式化要插入的代码
        string formattedCode = FormatCodeWithIndent(insertCode, indent);

        // 插入代码并保持原有缩进
        return code.Insert(position, "\n" + formattedCode + indent);
    }

    private static string GetIndent(string code, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (!char.IsWhiteSpace(code[i]))
            {
                return code.Substring(start, i - start);
            }
        }
        return "";
    }

    private static string FormatCodeWithIndent(string code, string baseIndent)
    {
        // 为每一行添加基本缩进
        string[] lines = code.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            // 保留原有缩进并添加基础缩进
            string trimmed = lines[i].TrimStart();
            string lineIndent = lines[i].Substring(0, lines[i].Length - trimmed.Length);
            lines[i] = baseIndent + lineIndent + trimmed;
        }
        return string.Join("\n", lines);
    }
}
public class CodePatch
{
    public string Entry { get; set; } = string.Empty;
    public PatchType Type { get; set; }
    public string Find { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string ExternalFile { get; set; } = string.Empty;
    public string Function { get; set; } = string.Empty;
    public int? ExpectedMatches { get; set; }
}
public enum PatchType
{
    Replace,
    ReplaceOnce,
    InsertBefore,
    InsertAfter
}
