static class ShortcutChecks
{
    public static void Run()
    {
        const int left = WindowsTap.Left, right = WindowsTap.Right;
        var tap = new WindowsTap();
        foreach (int side in new[] { left, right })
        {
            Checks.Require(!tap.Update(side, false, true), "release without press");
            Checks.Require(!tap.Update(side, true, true) && !tap.Update(side, true, true),
                "key down and auto-repeat must not launch");
            Checks.Require(tap.Update(side, false, true) && !tap.Update(side, false, true),
                "one action per Windows key tap, including the replacement key-up");
            tap.Update(side, true, false);
            tap.Update(side, true, true);
            Checks.Require(!tap.Update(side, false, true), "pre-existing modifier or blocked press");
            tap.Update(side, true, true);
            Checks.Require(!tap.Update(side, false, false), "blocked at release");
            tap.Update(side, true, true);
            tap.Reset();
            Checks.Require(!tap.Update(side, false, true), "focus or shortcut changed mid-press");
            foreach (int other in new[] { 0x45, 0x4C, 0x20, 0x09, 0x10, 0x11, 0x12, 0x25 })
            {
                tap.Update(side, true, true);
                Checks.Require(!tap.Update(other, true, true), "Windows chord");
                tap.Update(other, false, true);
                tap.Update(side, true, true);
                Checks.Require(!tap.Update(side, false, true), "repeat must not rearm after a chord");
            }
        }
        tap.Update(left, true, true);
        tap.Update(right, true, true);
        Checks.Require(!tap.Update(left, false, true) && !tap.Update(right, false, true),
            "both Windows keys pressed together");
        Checks.Require(GridKey.KeyText(0, left) == "Windows key" && GridKey.KeyText(0, right) == "Windows key"
            && GridKey.KeyText(2, 32) == "Ctrl + Space", "shortcut labels");
        System.Console.WriteLine("Passed Windows key taps, repeat, chords, focus changes and shortcut labels.");
    }
}
