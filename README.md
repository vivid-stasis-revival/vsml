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
        2：在函数体开头插入 Value。Function 为空时，在 Entry 开头插入。
        3：在函数体末尾插入 Value。Function 为空时，在 Entry 末尾插入。
5. Function：目标函数名称，仅在 Type 为 2 或 3 时使用。
6. ExternalFile：/codepatches 中的文件名；若指定该项，则会忽略 Value。
7. ExpectedMatches（可选）：本次修改前必须匹配的次数，取非负整数。

所有模组完成常规修补后，VSML 按原模组顺序依次应用各模组根目录的 `codepatches.final.json`。
最终补丁能看到此前所有修补的结果。两种清单使用相同的字段和 `codepatches/` 目录。最终阶段不会再次导入 `codes/`，模组也可以只有最终补丁。

VSML 按清单顺序在当前代码中统计匹配次数。类型 0 和 1 都统计所有区分大小写、互不重叠的 `Find`，但类型 1 只替换第一处。
类型 2 和 3 统计匹配的函数声明。省略 `Function` 时，整个条目算一个目标。
匹配次数不符时，VSML 在写入游戏文件前停止。若不指定 `ExpectedMatches`，找不到匹配文本不会中止修补。
最终清单和含断言的清单遇到条目缺失或反编译失败时也会停止。`--dry-run` 只报告清单，不执行断言。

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
        2: Insert Value at the start of the function body. Without Function, insert it at the start of the entry.
        3: Insert Value at the end of the function body. Without Function, insert it at the end of the entry.
5. Function: name of the target function, only used when Type is 2 or 3.
6. ExternalFile: file name in `codepatches/`. This file takes precedence over Value.
7. ExpectedMatches (optional): the required number of matches before this edit. Use a non-negative integer.

### Final code patches and match counts

Use `codepatches.final.json` in the mod root to edit code after all mods finish their ordinary patches.
VSML uses the same mod order for both passes. Each final manifest sees the results of earlier final manifests.
Both manifests use the same JSON fields and the same `codepatches/` directory for `ExternalFile`.
The final pass does not import `codes/` again. A mod can contain only a final manifest.

VSML counts matches in the current text. This text includes earlier edits in the same manifest.

- Types 0 and 1 count all non-overlapping, case-sensitive occurrences of `Find`. Type 1 still replaces only the first.
- Types 2 and 3 count matching function declarations. Without `Function`, the entry itself counts as one target.
- Without `ExpectedMatches`, a missing text match does not stop the build.

For example, this patch requires exactly one matching call:

```json
[
  {
    "Entry": "gml_Object_obj_note_rendering_Step_0",
    "Type": 1,
    "Find": "input_lane_check_pressed(lane.input)",
    "Value": "replay_input_pressed(i)",
    "ExpectedMatches": 1
  }
]
```

A count mismatch stops the build before VSML writes the game file.
Final manifests and manifests with assertions also stop on missing code entries or decompilation errors.
`--dry-run` reports the manifests without applying the patches or evaluating match counts.

Run the in-memory regression test without a game file:

```sh
dotnet run --project tests/CodePatches -c Release
```

VSML patches strings before code. If an Excel file changes a string, use the new text in `Find`.
