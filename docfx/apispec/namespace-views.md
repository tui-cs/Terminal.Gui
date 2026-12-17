---
uid: Terminal.Gui.Views
summary: Built-in UI controls and widgets.
---

The `Views` namespace contains the complete collection of built-in UI controls derived from @Terminal.Gui.ViewBase.View.

## Control Categories

**Basic Controls**
- Label, Button, CheckBox, RadioGroup, ProgressBar

**Text Input**
- TextField, TextView, AutocompleteTextField

`TextField` supports bidirectional single-line editing with horizontal or vertical rendering. Its insertion point and selection use grapheme indices in input order. [TextField caret position](~/docs/cursor.md#textfield-caret-position)

**Data Display**
- ListView, TableView, TreeView

`ListView` supports multi-line items, column headers, header-driven sorting, and column footers. See [ListView](~/docs/listview.md).

**Containers**
- Window, Dialog, FrameView, TabView, TileView

**Selection**
- OptionSeletor, FlagSelector, ColorPicker, DatePicker, Slider, NumericUpDown

**Menus & Navigation**
- MenuBar, ContextMenu, StatusBar, Shortcut, Link

**Dialogs**
- Prompt, MessageBox, FileDialog, OpenDialog, SaveDialog, Wizard

**Specialized**
- CharMap, HexView, GraphView, ImageView, LineView, ScrollBarView

All views inherit:
- Adornments (Margin, Border, Padding)
- Built-in scrolling
- Focus management
- Keyboard/mouse bindings
- User arrangement (Movable, Resizable)

## Raster Image Views

`ImageView` displays `Color[,]` pixel buffers. With `UseRasterGraphics` enabled, it prefers Kitty graphics, falls back to Sixel, and uses cell rendering when no raster protocol is available. Use `UseRasterGraphics` and `IsUsingRasterGraphics` for new code; `UseSixel` and `IsUsingSixel` remain obsolete compatibility shims.

## See Also

- [Views Overview](~/docs/views.md) - Complete list with examples
- [View Deep Dive](~/docs/View.md) - Base view architecture
