# Design guide

This file records the UI rules that Helix follows. The rules come from public design guides for
desktop apps:

- [Microsoft Fluent 2 design principles](https://learn.microsoft.com/windows/apps/design/signature-experiences/design-principles)
  and the [Windows app design basics](https://learn.microsoft.com/windows/apps/design/basics/):
  calm surfaces, clear hierarchy, one accent color, controls that show their state.
- [Apple Human Interface Guidelines](https://developer.apple.com/design/human-interface-guidelines/):
  content first, clear primary action, plain labels, no decoration without a job.
- [Material Design 3](https://m3.material.io/): 8 px spacing grid, type scale, state layers.
- [Web Content Accessibility Guidelines 2.1](https://www.w3.org/TR/WCAG21/): text contrast of at
  least 4.5:1, and no state that is shown by color alone.

## Rules

1. **One idea per area.** The window reads top to bottom: what Helix does, where the files are,
   what will happen (plan), how far it is (progress), what it does (options), what happened
   (activity). Do not mix these areas in one card.
2. **One accent color.** Indigo `#4C7DFF` marks the primary button, focus rings, selection and
   active progress. Green, amber and red mean success, warning and failure only.
3. **Neutral surfaces.** A dark slate ramp (`#0B1018` window, `#131A26` card, `#182131` row).
   Cards have a 1 px border and no shadows, gradients or glow images.
4. **8 px spacing grid.** Margins and gaps are 8, 12, 16 or 24 px. Controls are 32, 36 or 40 px
   high. Inner padding is 12 to 16 px.
5. **Small radius set.** 8 px for controls and rows, 12 px for cards and notices. Nothing else.
6. **Type scale.** 11 px labels (uppercase, letter spacing not needed), 12 px captions,
   13 px body, 15 px section titles, 24 px page title. Regular weight for body, SemiBold for
   titles and buttons. No Bold body text.
7. **Short labels.** "Setup folder", "Install folder", "Check hashes (MD5)". The caption under a
   label says what it does in one sentence.
8. **State = color + text.** An archive says "Extracting", "Checked · 57 files",
   "Already in place · 57 files", "Deleted · 62 GB freed" or "Kept · not deleted". The pill
   color adds to the words, it does not replace them.
9. **Clear primary action.** One filled button per screen: **Install and free space**. Secondary
   actions are outlined; small actions are quiet (soft accent background).
10. **Feedback close to the cause.** The update notice sits in the bottom-right corner with a
    short line and one **Download** button. A failure keeps the window open and writes the
    detail to the activity log.
11. **Keyboard and focus.** Every control keeps a visible focus border (accent color). The log
    is read-only and not in the tab order.
12. **No text in images, no icons without a label.** The small glyphs in the title bar and the
    empty state are decoration; every action has a word.

## Where it lives

- `src/Helix.App/Themes/Colors.xaml`: the color ramp and state colors.
- `src/Helix.App/Themes/Styles.xaml`: type, buttons, fields, toggles, progress bars, log, scroll
  bars and tooltips.
- `src/Helix.App/MainWindow.xaml`: layout. Bindings only; no logic in code-behind.
