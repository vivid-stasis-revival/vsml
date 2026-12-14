> [!CAUTION]
> 该VSML分支旧开发者已停止维护 请前往 https://github.com/vivid-stasis-revival/GamemakerUniversalModLoader 获取新版

## 简介

- 这个工具的原作者并不是我，我只是暂时帮忙维护这个工具。
- 这个工具使用了[Underanalyzer](https://github.com/UnderminersTeam/Underanalyzer)]和[UndertaleModTool](https://github.com/UnderminersTeam/UndertaleModTool)的部分模块，所以也请支持他们！

## Description

- The origin author of this tool wasn't me, it just temporarily maintained by me.
- This tool used parts codes of [Underanalyzer](https://github.com/UnderminersTeam/Underanalyzer) and [UndertaleModTool](https://github.com/UnderminersTeam/UndertaleModTool), please support them as well!

## Build with the child script index fix

Initialize the submodules. Apply the VSML patch before you build:

```sh
git submodule update --init --recursive
sh patches/apply.sh
dotnet build vividstasisModLoader -c Release
```

VSML stores this patch in `patches/undertale-mod-tool-child-script-indices.patch`. The patch changes the local UndertaleModTool source without changing the submodule commit.
The patch keeps the matching prefix of the `CODE` and `SCPT` tables intact during child function imports on GameMaker 2024.14 and later.
It does not rewrite the game’s tween library. If you update the submodule, apply the patch again. Run the regression test after the update.

Run the regression test with an unmodified vivid/stasis 6.2.2.2 data file:

```sh
dotnet run --project tests/ScriptIndices -c Release -- /path/to/stock/data.win
```

## 使用说明

对于 /excel 中的每个 *.xlsx：A 列必须是原文，B 列必须是修改后的文本。

对于 /raw 中的文件：会用同名文件替换游戏目录中的对应文件。

关于 codepatches.json：
1. Entry：代码条目名称。
2. Find：仅在 Type 为 0 或 1 时使用。
3. Value：当 Type 为 0 或 1 时，表示替换后的代码；当 Type 为 2 或 3 时，表示将要插入的代码。
4. Type：
        0：将找到的所有字符串都替换为 Value。
        1：将找到的第一个字符串替换为 Value。
        2：在 Function 前插入 Value；当 Function 为空时，Value 会插入到该 Entry 末尾。
        3：在 Function 后插入 Value；当 Function 为空时，Value 会插入到该 Entry 开头。
5. Function：目标函数名称，仅在 Type 为 2 或 3 时使用。
6. ExternalFile：/codepatches 中的文件名；若指定该项，则会忽略 Value。

## Use Guide

For each *.xlsx in /excel: column A must be the original text, and column B must be the modified text.

For files in /raw: every file with the same name in the game folder will be replaced.

For codepatches.json:
1. Entry: name of the code entry.
2. Find: only used when Type is 0 or 1.
3. Value: when Type is 0 or 1, this means the modified code; when Type is 2 or 3, this means the code to be inserted.
4. Type:
        0: Replace all found strings with Value.
        1: Replace the first found string with Value.
        2: Insert Value before Function; when Function is empty, Value will be inserted at the end of the entry.
        3: Insert Value after Function; when Function is empty, Value will be inserted at the beginning of the entry.
5. Function: name of the target function, only used when Type is 2 or 3.
6. ExternalFile: name of the file in /codepatches; if this is specified, Value will be ignored.

Please note: the program patches strings before patching codes.
So if you patched strings with *.xlsx, you should change the "Find" value to the modified text.
