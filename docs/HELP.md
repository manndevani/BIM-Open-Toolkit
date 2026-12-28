# Help: BIM Open Toolkit for Revit

Open a project, then use the **BIM Open Toolkit** tab. The tools do not work in the family editor.
Tools that change the model show a preview first, and one Undo reverts the change.

## Export Sheets

1. Choose a folder, and tick **PDF**, **DWG** or both.
2. Set the file name rule. Use `{Number}`, `{Name}`, `{Revision}`, `{RevisionDate}`, `{ProjectNumber}`, `{ProjectName}`, `{Date}`, or any sheet parameter in braces.
3. Tick the sheets and press **Export**. The **Result** column shows what happened to each sheet.

Existing files are skipped unless you tick **Replace existing files**. **One combined PDF** puts all ticked sheets in one file.

## Export Data

Choose the elements, then **Properties** or **Coordinates**. Both write a CSV file.
Coordinates assume the project's site location marks the model's internal origin, so check one known point first.

## Parameters in Excel

1. Choose a category, tick the parameters and press **Export**.
2. Edit the cells in Excel and save. Keep the **Unique ID** column. You can delete or move other columns and rows.
3. Press **Import**, check the list of changes, then press **Apply changes**.

Read-only parameters are marked. Type parameters are not included, because one cell would change many elements.

## Bulk Rename

Choose sheet numbers, sheet names, view names, room numbers or room names. Tick the items and set a rule: find and replace, prefix, suffix, upper or lower case, or numbering.
The preview marks duplicate and forbidden names. If Revit refuses one item, nothing is changed.

## Warnings Manager

Pick a warning type to see the elements behind it. **Select in model** selects them in Revit. **Export** writes an Excel list.

## Model Health

A read-only check of file size, warnings, CAD imports, unplaced rooms, unused elements and more. The limits are rules of thumb, not Autodesk limits.

## Find by ID

Paste element ids or unique ids in any format and press **Find**. Ids that are not in the model are listed.

## Problems

- **The tab is missing:** close Revit, install again, and choose **Always Load** if Revit asks about the add-in.
- **The toolkit loads twice or shows an error at start-up:** you have both the GitHub version and the store version. Run `Uninstall.cmd` from the GitHub download, or uninstall the store version.
- **Anything else:** [report it](https://github.com/manndevani/BIM-Open-Toolkit/issues) with your Revit version. Reports are public, so leave out confidential project information.

[Privacy policy](PRIVACY.md) · [Project page](https://github.com/manndevani/BIM-Open-Toolkit)
