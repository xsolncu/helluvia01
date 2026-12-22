using System;
using helluvia01.Content.UI;

var pointer = new CodexPointer();
var frame = pointer.Update(true, true, true);
if (CodexInteraction.Resolve(frame.LeftPressed, frame.RightPressed, CodexTarget.Unbind, false) != CodexAction.None)
    throw new InvalidOperationException("A denied seal on a simultaneous press must not unbind a pact.");

frame = pointer.Update(false, false, true);
if (!frame.BlocksPointer || frame.LeftPressed || frame.RightPressed)
    throw new InvalidOperationException("After releasing left, right must keep capture outside without a second action.");

frame = pointer.Update(true, true, true);
if (CodexInteraction.Resolve(frame.LeftPressed, frame.RightPressed, CodexTarget.Bind, true) != CodexAction.Bind)
    throw new InvalidOperationException("A held right button must not override a fresh left press.");

frame = pointer.Update(false, false, false);
if (frame.BlocksPointer)
    throw new InvalidOperationException("Releasing both buttons must clear capture.");

Console.WriteLine("PASS: mixed-button Codex capture and denied-seal lifecycle.");
