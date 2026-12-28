# BIM-Open-Toolkit

Free, open-source tools for everyday work in **Autodesk Revit** and **Navisworks Manage**.
They run entirely on your computer: no account, no telemetry, no internet connection.

## Revit tools

| Tool | What it does |
|---|---|
| **Export Sheets** | Exports many sheets to PDF and DWG, named by a rule such as `{Number} - {Name} - {Revision}`. Can combine sheets into one PDF. |
| **Parameters in Excel** | Exports the instance parameters of a category to Excel, then shows every change before importing it. |
| **Bulk Rename** | Renames or renumbers sheets, views and rooms, with find and replace, prefix, suffix, case and numbering. |
| **Warnings Manager** | Groups warnings by type, selects the elements behind them, exports to Excel. |
| **Model Health** | Read-only check of file size, warnings, CAD imports, unplaced rooms, unused elements and more. |
| **Export Data** | Exports all properties, or shared and geographic coordinates with MEP connections, to CSV. |
| **Find by ID** | Selects elements from a pasted list of element ids or unique ids. |

## Navisworks tools

| Tool | What it does |
|---|---|
| **Group Clashes** | Groups clash results by level, grid intersection, or the element involved. |
| **Clash Report** | Writes every clash test to one Excel workbook with a status summary. |
| **Search Sets from Property** | Creates one live search set for each value of any property. |
| **Export Properties** | Writes the properties of all appended models, or the selection, to CSV. |

## Install

1. Download `BIM-Open-Toolkit.zip` from [Releases](https://github.com/manndevani/BIM-Open-Toolkit/releases) and extract it.
2. Close Revit and Navisworks.
3. Double-click `Install.cmd`. It finds your installed versions. Administrator rights are not needed.
4. Start Revit. It will say the add-in is unsigned; choose **Always Load**.

In Revit, use the **BIM Open Toolkit** tab. In Navisworks, use the **Tool add-ins** tab.
To remove everything, run `Uninstall.cmd`. See the [help page](https://github.com/manndevani/BIM-Open-Toolkit/blob/main/docs/HELP.md) for how to use each Revit tool, and the [privacy policy](https://github.com/manndevani/BIM-Open-Toolkit/blob/main/docs/PRIVACY.md).

## Supported versions

| Product | Versions | Tested in the real application |
|---|---|---|
| Revit | 2024, 2025, 2026 | No, these only compile so far |
| Revit | 2027 | Yes: automated tests run every tool and open every window on a small test model |
| Navisworks Manage | 2024, 2025, 2026, 2027 | No, these only compile so far |

Try the untested versions on a copy of your model first, and please report what you find.

Navisworks Simulate and Freedom are not supported.

## Good to know

- Bulk rename, Excel import and clash grouping show a preview first, and are one step to undo.
- Excel import covers instance parameters. Type parameters are not included, because one cell would change many elements.
- Numbers are exported the way Revit displays them. Only cells you change are written back, so rounding does not alter your model.
- Latitude and longitude assume the project's site location marks the model's internal origin. Check a known point before relying on them.
- Model Health limits are rules of thumb, not Autodesk limits.

## Build from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download). Revit and Navisworks are not needed to build.

```powershell
.\build.ps1
```

This runs the unit tests, builds every version, and creates `dist\BIM-Open-Toolkit.zip`.

| Folder | Contents |
|---|---|
| `src/Core` | Logic with no Autodesk dependency: Excel and CSV files, naming, grouping, geodesy |
| `src/Ui` | Shared window helpers |
| `src/Revit`, `src/Navisworks` | The two plugins |
| `tests/Core.Tests` | Unit tests |
| `tests/Revit.SmokeTests` | Add-in that runs the Revit tools on a model it builds, inside Revit 2027 |

Bug reports and pull requests are welcome. Please include your Revit or Navisworks version.

## Support this project

The toolkit is free. If it saves you time, you can support its development:

- [Sponsor on GitHub](https://github.com/sponsors/manndevani)
- [Buy me a coffee](https://buymeacoffee.com/manndevani)

## Licence

[MIT](LICENSE). This project is independent and is not affiliated with or endorsed by Autodesk.
Autodesk, Revit and Navisworks are trademarks of Autodesk, Inc.
