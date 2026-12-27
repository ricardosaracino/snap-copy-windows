# Snap Paste for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/snap-paste.md) · [Privacy](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/PRIVACY.md)

Paste files, text and screenshots into the existing selection review.

Uses ordinary v2 files and the local review queue. Pairing is optional.

## Integration points

Use the focused app clipboard action in `PreviewView.xaml.cs`. Reuse `FileSelection.cs`, `UploadPrivacy.cs` and `UploadQueue.cs`.

## Implementation

1. Read from a button or Ctrl+V only outside text and key fields. Stage text and screenshots under unique names in private temporary storage. Reuse ordinary file selection for storage items and plain text for links.
2. Review generated items alongside selected files. Clean up only app-owned copies after retries finish. Offer Copy on a validated text preview without reporting a saved file.

## Acceptance

Exercise a busy clipboard, mixed formats, unsupported payloads, keyboard focus, approved and denied uploads, and a closed window with pending staged files.

**Cross-client check [SP](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Round-trip Unicode text, multiline code, a link and a screenshot. Deny clipboard access and confirm manual fallback. Cancel without a network write.
