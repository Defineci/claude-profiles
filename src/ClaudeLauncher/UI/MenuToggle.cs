using System;
using System.Windows;
using System.Windows.Controls;

namespace ClaudeLauncher.UI;

/// <summary>
/// Makes a drop-down menu behave like a real drop-down: pressing the button again while the menu is open closes it.
/// (Without this, the first press closes the menu because the click is outside it, and the same press then opens it again.)
/// One instance per button.
/// </summary>
public class MenuToggle
{
    ContextMenu _menu;
    long _closedAt = -100000;
    bool _suppress;

    /// <summary>Call once with the button (or chip) that opens the menu.</summary>
    public void Attach(UIElement target)
    {
        // Runs before the click is handled: was the menu open (or just closed by this very press)?
        target.PreviewMouseLeftButtonDown += (s, e) =>
        {
            _suppress = (_menu != null && _menu.IsOpen) || Environment.TickCount64 - _closedAt < 250;
        };
    }

    /// <summary>Call at the start of the click handler: true means "do not open, the menu was just closed by this press".</summary>
    public bool ShouldSkip()
    {
        bool skip = _suppress || Environment.TickCount64 - _closedAt < 350;
        _suppress = false;
        if (skip && _menu != null && _menu.IsOpen) _menu.IsOpen = false;
        return skip;
    }

    /// <summary>Call with each menu that is about to be shown.</summary>
    public void Track(ContextMenu menu)
    {
        _menu = menu;
        menu.Closed += (s, e) => { _closedAt = Environment.TickCount64; };
    }
}
