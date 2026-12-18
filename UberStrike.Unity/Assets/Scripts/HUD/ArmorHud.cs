using UnityEngine;

public class ArmorHud : Singleton<ArmorHud>
{
    private MeshGUIText _defenseBonusText;
    private MeshGUIText _defenseBonusSymbol;
    private MeshGUIText _defenseBonusValue;
    private MeshGUIText _armorCarriedText;
    private MeshGUIText _armorCarriedSymbol;
    private MeshGUIText _armorCarriedValue;

    private Animatable2DGroup _meshGUITexts;

    public int ArmorCarried
    {
        set { _armorCarriedValue.Text = value.ToString(); }
    }

    public int DefenseBonus
    {
        set { _defenseBonusValue.Text = value.ToString(); }
    }

    public bool Enabled
    {
        set { _meshGUITexts.IsEnabled = value; }
    }

    private ArmorHud()
    {
        _armorCarriedValue = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleRight);
        _armorCarriedSymbol = new MeshGUIText("AP", HudAssets.Instance.HelveticaBitmapFont, TextAnchor.MiddleRight);
        _armorCarriedText = new MeshGUIText("Armor Carried", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleRight);

        _defenseBonusValue = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleRight);
        _defenseBonusSymbol = new MeshGUIText("%", HudAssets.Instance.HelveticaBitmapFont, TextAnchor.MiddleRight);
        _defenseBonusText = new MeshGUIText("Defense Bonus", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleRight);

        HudStyleUtility.Instance.SetBlueStyle(_defenseBonusText);
        HudStyleUtility.Instance.SetBlueStyle(_defenseBonusSymbol);
        HudStyleUtility.Instance.SetBlueStyle(_defenseBonusValue);
        HudStyleUtility.Instance.SetBlueStyle(_armorCarriedText);
        HudStyleUtility.Instance.SetBlueStyle(_armorCarriedSymbol);
        HudStyleUtility.Instance.SetBlueStyle(_armorCarriedValue);

        _meshGUITexts = new Animatable2DGroup();
        _meshGUITexts.Group.Add(_armorCarriedValue);
        _meshGUITexts.Group.Add(_armorCarriedSymbol);
        _meshGUITexts.Group.Add(_armorCarriedText);
        _meshGUITexts.Group.Add(_defenseBonusValue);
        _meshGUITexts.Group.Add(_defenseBonusSymbol);
        _meshGUITexts.Group.Add(_defenseBonusText);

        _meshGUITexts.IsEnabled = false;
    }

    private const float LookHeight = 720f;
    private const float PercentY = 415f; // "%" centred on the number
    private const float ApY = 329.2f;    // "AP" on the number's baseline
    private const float ApX = 602f;      // same gap to the number as "0 %", right edge on the label's

    public void Update()
    {
        // Laid out next to the shop's loadout panel, in the same scaled menu units as the panels.
        // Mobile has its own shop layout and keeps the original screen-pixel layout.
        bool desktop = !MobileMenuScale.Active;
        float s = desktop ? MobileMenuScale.Scale : 1f;
        float right = Screen.width / s;

        // Desktop: the 720p look at every resolution. Mesh text grows with the screen height
        // (orthographic HUD camera) while these offsets follow the menu scale, so above 720p the
        // text outgrew its gaps and the values ran into their labels. Size the text to the menu
        // as it is at 720p, and use 720p's offset for the wider numbers.
        float t = desktop ? s * LookHeight / Screen.height : 1f;
        float delta = (desktop ? LookHeight : Screen.height) * 20f / 660f - 20f;

        _armorCarriedValue.Position = new Vector2(right - 625 - delta, 327) * s;
        _armorCarriedValue.Scale = Vector2.one * 0.4f * t;
        // "AP" sits on the number's baseline, as far from it as the "%" below.
        _armorCarriedSymbol.Position = new Vector2(right - (desktop ? ApX : 605f), desktop ? ApY : 331.2f) * s;
        _armorCarriedSymbol.Scale = Vector2.one * 0.25f * t;
        _armorCarriedText.Position = new Vector2(right - 602, 352) * s;
        _armorCarriedText.Scale = Vector2.one * 0.25f * t;

        _defenseBonusValue.Position = new Vector2(right - 620 - delta, 417) * s;
        _defenseBonusValue.Scale = Vector2.one * 0.4f * t;
        // "%" centred on the number (it sat lower than the digit's middle).
        _defenseBonusSymbol.Position = new Vector2(right - 602, desktop ? PercentY : 421f) * s;
        _defenseBonusSymbol.Scale = Vector2.one * 0.3f * t;
        _defenseBonusText.Position = new Vector2(right - 602, 442) * s;
        _defenseBonusText.Scale = Vector2.one * 0.25f * t;
    }
}