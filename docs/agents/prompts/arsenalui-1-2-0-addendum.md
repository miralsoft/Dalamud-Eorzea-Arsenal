# Addendum to the ArsenalUI 1.2.0 prompt

Points found while reworking the plugin after `arsenalui-1-2-0.md` was handed over. Same rules as there.

1. **`WhatsNew` with older notes folded.** The plugin shows the newest note with `WhatsNew` and wraps every
   older one in a `Section` titled "1.3.0 · 29.11.2026"; the card inside repeats the version and the date.
   Let `WhatsNew` take all notes and fold the older ones itself (header with version and date, card body
   without repeating them), or let a card hide its own header.
2. **Rail entry without a selection.** The plugin keeps a page without a rail entry (the log, reached from the
   title bar) and sets `Page = -1` while it is shown, so no entry is lit. Make that a supported state
   (no entry selected; nav scroll must not jump for -1), and/or let a nav item be an action that does not
   change the selection (the plugin's "Problem melden" entry opens a window).
3. **`AccountConnect` disconnect.** Its "Trennen" is a bare text link for a far-reaching action: a real
   button with a confirmation.
