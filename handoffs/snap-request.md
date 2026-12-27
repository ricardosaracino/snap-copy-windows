# Snap Request for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/snap-request.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

Keep multi-contributor collection separate from a one-phone Receive session.

Requires isolated owner and contributor grants, independent storage limits and owner events.

Related handoffs — [Shared WebSockets](websockets.md)

## Integration points

Start with a clear entry to the owner page on snapcopy.cc from the existing selection UI. Treat native owner controls as a later extension of the receive view.

## Implementation

1. Open a fresh request page without passing any local folder, active upload or credentials. Let the owner configure limits and receive their private view in the browser.
2. For native owner support, use a separate owner grant and private collection reads. Review names and destinations, preserve collisions and never construct a standard public link for submissions.

## Acceptance

Check a closed collection, identical filenames and a lost owner grant. Existing Explorer send and Receive actions continue to work independently.

**Cross-client check [SR](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Two contributors submit the same filename. Verify neither sees the other, the owner receives both and closing intake prevents further publication.
