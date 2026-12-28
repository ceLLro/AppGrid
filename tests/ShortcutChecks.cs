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
        Checks.Require(ShortcutBinding.KeyText(0, left) == "Windows key" && ShortcutBinding.KeyText(0, right) == "Windows key"
            && ShortcutBinding.KeyText(2, 32) == "Ctrl + Space", "shortcut labels");
        System.Console.WriteLine("Passed Windows key taps, repeat, chords, focus changes and shortcut labels.");
        foreach (var binding in new[] {
            new ShortcutBinding(true, 0, left), new ShortcutBinding(true, 2, 32),
            new ShortcutBinding(false, 0, left), new ShortcutBinding(true, 7, 0x4B) })
        {
            var restored = ShortcutBinding.Decode(binding.Value);
            Checks.Require(restored.Enabled == binding.Enabled && restored.Key == binding.Key &&
                restored.Modifiers == binding.Modifiers, "shortcut settings round trip");
        }
        foreach (var invalid in new object[] { null, "wrong", -1, 0x10041, 0x10442, 0x10844, 0x10210, 0x10173, 0x1021B })
            Checks.Require(!ShortcutBinding.Decode(invalid).Enabled, "invalid shortcut must stay disabled");
        Checks.Require(SignIn.StartupCommand(@"C:\Apps\App Grid.exe") == "\"C:\\Apps\\App Grid.exe\" --startup",
            "quiet startup path with spaces");
        var area = new System.Drawing.Rectangle(0, 0, 2560, 1392);
        foreach (int height in new[] { 304, 811, 1050 })
        {
            var point = Menu.BottomCenter(area, 480, height);
            Checks.Require(point.X == 1040 && point.Y + height == area.Bottom, "fixed anchor above taskbar");
        }
        var offset = new System.Drawing.Rectangle(-1280, -20, 1280, 672);
        var place = Menu.BottomCenter(offset, 517, 645);
        Checks.Require(place.X == -899 && place.Y == 7, "offset work area and odd scaled width");
        System.Console.WriteLine("Passed shortcut persistence, disabled state, sign-in command and bottom-center positioning.");
    }
}
