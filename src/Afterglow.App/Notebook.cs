namespace Afterglow;

partial class Shell
{
    readonly AuraSync aura = new();
    readonly bool auraInstalled = AuraDevice.Installed;
    TextBlock? auraMessage;
    double testingTo, nextAura, testStart;
    bool Testing => testingTo > Time.Now;
    string AuraStatus => !auraInstalled ? "Install ASUS Aura Sync in Armoury Crate" :
        isolated || !P.AsusSync ? "Controlled by Armoury Crate" : aura.Status;
    void SetAura(bool enabled)
    {
        P.AsusSync = enabled;
        if (!enabled) { testingTo = 0; aura.Set(null); }
        Menu(); Save(); Watch();
    }
    void AuraPanel()
    {
        if (!auraInstalled || isolated) return;
        Section("ASUS Aura Sync");
        auraMessage = Text(AuraStatus, 12, Soft);
        Add(Row(Check("Keyboard and light bar", P.AsusSync, SetAura),
            Btn("Test lights", () =>
            {
                E.Hidden = false;
                testStart = 0;
                testingTo = Time.Now + 16000;
                if (P.AsusBrightness == 0) P.AsusBrightness = .74;
                SetAura(true); ChangeTab(0);
            })),
            Slide("Light brightness", P.AsusBrightness, 0, 1, x => { P.AsusBrightness = x; Save(); }, .05),
            auraMessage);
        Info("Follows the rim and sung words. Pause, hide or turn off sync to return control to Armoury Crate.");
    }
    void Notebook(Frame f, bool force)
    {
        if (isolated || !auraInstalled) return;
        var v = P.Visual;
        bool test = Testing;
        if (E.Hidden || E.Suspended || !P.AsusSync || P.AsusBrightness <= 0 ||
            !test && (!E.Playing || !v.Glow || v.Motion == "Off" || v.Opacity <= 0))
        {
            testingTo = 0; aura.Set(null); return;
        }
        if (!force && f.Now < nextAura) return;
        nextAura = f.Now + 29;
        if (test)
        {
            if (testStart == 0 && aura.Connected)
            {
                testStart = f.Now;
                testingTo = testStart + 6000;
            }
            double elapsed = testStart == 0 ? 0 : f.Now - testStart;
            var palette = f.Art == null ? Pair.Default : f.Palette;
            var lights = LightScore.At(palette, f.Reduced ? 0 : elapsed / 4800,
                new(), Demo.Song, elapsed, .55, 0, null, f.Reduced);
            aura.Set(new(lights, 0, lights.Colors.Light, P.AsusBrightness));
            return;
        }
        Host? screen = null;
        foreach (var h in hosts)
        {
            if (h.Suppressed || !h.Enabled || !(h.Dedicated || h.O.Rim)) continue;
            screen ??= h;
            if (h.Active) { screen = h; break; }
        }
        if (screen == null) { aura.Set(null); return; }
        aura.Set(NotebookFrame(f, v, screen.LightingSurface, P.AsusBrightness * screen.O.Bright));
    }
    internal static NotebookLight NotebookFrame(Frame f, Look v, Surface? layer, double brightness)
    {
        var score = LightScore.At(f.Palette, f.Phase, f.Audio, f.Doc, f.Ms,
            v.Motion == "Music" ? v.Reaction : 0, f.Seed, layer?.VocalPosition, f.Reduced || v.Motion == "Still");
        Lab? ink = v.Lyrics ? layer?.VocalColor ?? (v.AutoAccent ? score.Colors.Light : Lab.Hex(v.Accent)) : null;
        var a = v.Mode == "Auto" ? f.Palette.First : Lab.Hex(v.A);
        var b = v.Mode == "Auto" ? f.Palette.Second : v.Mode == "Duo" ? Lab.Hex(v.B) : a;
        bool blackStop = b.L < .001 && a.L > .001;
        return new(score, f.Phase, ink, brightness * v.Opacity,
            v.Mode == "Auto" && !v.Arc, a, blackStop ? a : b, v.Arc || v.Mode == "Dark Arc" || blackStop, v.BrightA, v.BrightB, v.AlphaA, v.AlphaB);
    }
}
