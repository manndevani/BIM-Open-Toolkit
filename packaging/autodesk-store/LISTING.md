# Autodesk store listing

Copy each part into the matching field of the submission form.

| Field | Value |
|---|---|
| App type | Desktop-based app |
| Operating system | Win64 |
| Language | English |
| App name | BIM Open Toolkit |
| Version | 1.0.1 |
| Price | Free |
| Compatible products | **Revit 2027 only.** Ticking a version states that you tested the app in it. |
| App file | `dist/Autodesk-Store/BimOpenToolkit.Revit.bundle.zip` (made by `build.ps1`) |
| App icon | `images/icon.png` |
| Screenshots | `images/1-ribbon.png` to `images/7-model-health.png`, captions below |
| Learn more URL | https://github.com/manndevani/BIM-Open-Toolkit |
| Privacy policy | https://github.com/manndevani/BIM-Open-Toolkit/blob/main/docs/PRIVACY.md |
| Categories (up to 4) | Pick the closest to: scheduling and productivity, documentation, data exchange, analysis |

## Short description

Free tools for everyday Revit work: export sheets to PDF and DWG, edit parameters in Excel, bulk rename, find warnings and check model health.

## App description

**BIM Open Toolkit** puts seven everyday tools on one Revit ribbon tab. It is free, with no account and no sign-in, and it works offline.

**Export**

- **Export Sheets:** export many sheets to PDF and DWG in one go. Name the files by a rule such as {Number} - {Name} - {Revision}, or combine the sheets into one PDF.
- **Export Data:** write element properties, or shared and geographic coordinates, to a CSV file.

**Edit**

- **Parameters in Excel:** export the instance parameters of a category, edit them in Excel, then review every change before it is applied.
- **Bulk Rename:** rename or renumber sheets, views and rooms with find and replace, prefix, suffix, upper or lower case, and numbering. The preview updates as you type.

**Check**

- **Warnings Manager:** group warnings by type, select the elements behind them, and export the list to Excel.
- **Model Health:** a read-only check of file size, warnings, CAD imports, unplaced rooms, unused elements and more.
- **Find by ID:** select elements from a pasted list of element ids or unique ids.

**Safe to try**

- Renaming and Excel import show a preview first, and one Undo reverts them.
- If Revit refuses one item in a bulk rename, nothing is changed.
- Existing files are not replaced unless you ask.
- Your data stays on your computer. Privacy policy: https://github.com/manndevani/BIM-Open-Toolkit/blob/main/docs/PRIVACY.md

The source code is public under the MIT licence: https://github.com/manndevani/BIM-Open-Toolkit

Autodesk and Revit are registered trademarks or trademarks of Autodesk, Inc., and/or its subsidiaries and/or affiliates in the USA and/or other countries. This app is not affiliated with or endorsed by Autodesk.

## Version description

First store release.

## Installation/Uninstallation

standard text

## General usage instructions

1. Open a project in Revit and choose the **BIM Open Toolkit** tab.
2. Click a tool. Tools that change the model show a preview first.
3. To revert a change, use Undo once.

**Export Sheets:** choose a folder, tick PDF or DWG, tick the sheets, press Export. The Result column shows what happened to each sheet.

**Export Data:** choose the elements, then Properties or Coordinates.

**Parameters in Excel:** choose a category, tick the parameters, press Export. Edit and save the workbook, keeping the Unique ID column. Press Import, check the list, press Apply changes.

**Bulk Rename:** choose what to rename, tick the items, set a rule, check the New column, press Rename.

**Warnings Manager:** pick a warning, then Select in model or Export.

**Model Health:** opens with the results. Export saves them to Excel.

**Find by ID:** paste ids and press Find.

Press F1 over any button, or open Help & About, for the full help page: https://github.com/manndevani/BIM-Open-Toolkit/blob/main/docs/HELP.md

## Support information

Report a problem or ask a question at https://github.com/manndevani/BIM-Open-Toolkit/issues. Please include your Revit version. Reports are public, so leave out confidential project information. You can also use the support contact shown on this page.

## Additional information

- Excel files are read and written directly, so Excel is not needed to export.
- Limits in Model Health are rules of thumb, not Autodesk limits.

## Known issues

- Type parameters are not included in Parameters in Excel.
- Latitude and longitude assume the project's site location marks the model's internal origin. Check one known point first.
- The tools do not work in the family editor.
- If you installed the toolkit from GitHub, remove it before installing the store version.

## Screenshot captions

1. All tools on one ribbon tab.
2. Export many sheets to PDF and DWG with your own file names.
3. Rename sheets, views and rooms with a live preview.
4. Choose the parameters to edit in Excel.
5. Review every change from Excel before it is applied.
6. Find the elements behind each warning.
7. Check what makes a model slow or untidy.

## Before you submit

- [ ] Try every tool on a copy of a real project in Revit 2027.
- [ ] Read the privacy policy. You are the publisher, so it speaks for you.
- [ ] Choose a support email. Autodesk requires one, and customers will see it.
- [ ] Do not add donation links to the listing: Autodesk may reject apps that contain solicitation.
