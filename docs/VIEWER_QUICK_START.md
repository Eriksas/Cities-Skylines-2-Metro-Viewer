# CS2 Metro Diagram Viewer Quick Start

Viewer version: `v0.1.0`

This is the first stable desktop Viewer release. The separately distributed
in-game Mod remains beta.

## Run

Double-click `MetroDiagram.Viewer.exe`.

The preview pane uses Microsoft WebView2. Current Windows installs usually have
the WebView2 Runtime already. If the Viewer opens but cannot show the preview,
install the Microsoft Edge WebView2 Runtime and restart the Viewer.

## Open JSON

Click `Open Default Export` if it is enabled, or click `Open JSON` and choose a metro JSON file.

Real CS2 exports are checked in this order:

```text
D:\CS2MetroDiagram\metro-export.json
Documents\CS2MetroDiagram\metro-export.json
Desktop\CS2MetroDiagram\metro-export.json
```

A sample file is included in the `samples` folder.

`Open Export Folder` opens the export folder so you can find JSON and saved SVG files.

Latest real exports remain `metro-export.json`. Timestamped snapshots are written under the `exports` subdirectory and can be opened manually with `Open JSON`.
If the CS2 mod is configured to export to another custom folder, use `Open JSON`
and choose that folder manually.

If a sibling layout override sidecar exists, the Viewer loads it automatically:

```text
metro-export-City-20260624-123456.json
metro-export-City-20260624-123456.layout-overrides.json
```

The sidecar can nudge station render positions, move labels, and hide/show
individual labels without modifying the export JSON.

## Preview

The Viewer renders the SVG preview inside the app using WebView2 and the same
renderer as the CLI. After you open a JSON file, the app switches to `Map
Preview` and shows the generated metro diagram directly; you do not need to save
the SVG first or open it manually in a browser.

Use `Preview` to choose the in-app preview scale. `Fit window` (the default) scales the whole sheet to fit the preview pane in both directions — the best overview for tall maps. `Fit width` scales to the pane width only. `100%` shows the SVG at its actual rendered pixel size and lets you scroll around large maps.

Layout modes:

- `geographic`: keeps normalized source coordinate geometry.
- `schematic-map`: product-facing official-map style schematic output from the topology-first layout engine, with transit-map framing and service/express visual defaults.

The older `schematic-lite` renderer has been removed from the toolchain.

The Viewer has two main tabs:

- `Map Preview`: renders the selected JSON as SVG.
- `Export Data`: shows schema/generator/game versions, export time, line and station counts, per-line stop/pathPoint details, per-station membership, warnings for stale exports or placeholder city names, and matching diagnostics-file status.

If a matching diagnostics file is found, click `Open Diagnostics` from the `Export Data` tab to open it.

The Windows executable includes a CS2 Metro Diagram app icon.

## Manual Edit

Change width, height, legend width, padding, line width, station radius, label font size, or grid size, then click `Refresh Preview`.

To make a manual station adjustment:

1. Open a JSON export.
2. Enable `Manual edit`.
3. Choose `Stations`.
4. Drag a station circle in the map preview.
5. Release the mouse button.

Station dragging moves the station render anchor and the route geometry for that
render. It does not modify `metro-export.json`.

While dragging, the WebView2 preview updates the selected station, its label, and
nearby route endpoints directly in the SVG so movement feels immediate. When you
release the mouse button, the Viewer saves the sidecar override and performs a
short delayed full renderer refresh to reconcile labels, routes, and diagnostics.

To move a label:

1. Enable `Manual edit`.
2. Choose `Labels`.
3. Drag a station label in the map preview.
4. Release the mouse button.

Label dragging moves only the label text. The station marker and routes stay in
place.

To adjust a route segment:

1. Enable `Manual edit`.
2. Choose `Segments`.
3. Drag a visible route segment in the preview.
4. Release the mouse button.

Segment dragging moves the segment endpoint station anchors together. It is a
sidecar-only edit, so the source export JSON is unchanged. If the Viewer cannot
identify two nearby endpoint stations for the clicked segment, it will ignore the
drag rather than guessing and risking a topology edit.

Use `Align H` or `Align V` after selecting a station or segment:

- With a station selected, the station aligns horizontally or vertically to the
  nearest connected neighbor station.
- With a segment selected, the two endpoint station anchors align to a shared
  horizontal or vertical axis.

These controls are intended for small cartographic corrections such as making a
nearly horizontal or vertical route segment read cleanly.

To name stations the game never named:

1. Click the top-level `Station names` button. The number on it is how many
   stations still have the game's default name.
2. Type a name and press Enter to move to the next stop. The list follows the
   lines, and the current stop is ringed on the map. Clicking a station on the
   map jumps to its row instead.
3. Empty the box to go back to the game's name. `Esc` drops what you are typing;
   `Undo` takes back the last saved name.

Only the map changes. Names are stored in the layout sidecar together with the
station's world position, because the game gives stations new ids every time a
save is loaded. Exporting again to the same `metro-export.json` keeps them. A
snapshot under `exports\` has a sidecar of its own and starts without names.

To add or edit a map element:

1. Open a JSON export.
2. Click the top-level `Map elements` button. It opens the element toolbar and
   switches the preview to icon editing automatically.
3. Choose an element type and click `Add element`.
4. Drag the element to its final map position.
5. Edit the selected element's title and text, then click `Apply text`.
6. Use `Delete element` or `Reset Selected` to remove it.

The element set includes airport, China Railway station, intercity rail, bus
terminal, ferry terminal, landmark/POI, information, and an editable
information box. Information boxes are useful for service notices, map notes,
and explanatory text. All map elements are manual cartographic annotations
stored in the layout sidecar; they are never added to exported game data.

To move several station nodes together:

1. Enable `Manual edit` and choose `Stations`.
2. Enable `Multi-select`.
3. Drag an empty area of the map to box-select stations, or Ctrl-click
   individual stations.
4. Drag any selected station to move the selected group.
5. `Align H`, `Align V`, and arrow-key nudging also operate on the selected
   group.

Multi-select changes render anchors only. It does not add, delete, merge, or
reorder stops in `metro-export.json`.

Useful manual-edit buttons:

- `Hide Label` / `Show Label`: hide or restore the selected station label.
- `Reset Selected`: remove the selected station, label, or icon edit.
- `Clear Edits`: remove all station, label, segment, and icon edits, and all
  station names, for the current JSON.
- `Open Edit File`: open or create the sidecar file in the system editor.

The Viewer saves these adjustments to the sibling layout override sidecar:

```text
metro-export-City-20260624-123456.layout-overrides.json
```

Disable `Manual edit` when you only want to pan or inspect the preview.

Use the label checkboxes to tune clutter:

- `Show default / non-important station labels`
- `Hide crowded labels`
- `Always show interchanges`
- `Always show terminals`

Use `Language` to switch the Viewer UI between English and Chinese. Viewer settings are saved to:

```text
Documents\CS2MetroDiagram\viewer-settings.json
```

`Reset Defaults` restores render and label defaults while keeping the current language.

## Save

Pick a format in the small dropdown next to `Save Map` (SVG / PNG / PDF), then
click `Save Map` — the save dialog opens pre-set to that format. Changing the
file extension in the dialog still switches the format:

- `.svg` — the vector document, openable in any browser.
- `.png` — a raster image at the map's full pixel size.
- `.pdf` — a single-page vector PDF with embedded fonts, ready for print.

Sheet text renders in the bundled Noto Sans SC (思源黑体, SIL OFL license
included) with a Microsoft YaHei fallback, so output looks the same on
machines without the font installed.
