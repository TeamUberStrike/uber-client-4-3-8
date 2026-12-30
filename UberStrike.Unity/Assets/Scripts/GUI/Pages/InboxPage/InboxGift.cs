using System.Linq;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;

/// <summary>
/// A bundle somebody gave as a gift, shown in the inbox. The server sends it as a private message from the giver
/// with HasAttachment set and the text of <see cref="CreateContent"/>. Players can not set HasAttachment, so
/// nobody can fake a gift by writing the text.
/// </summary>
public class InboxGift
{
    public const string Title = "You have received a gift";

    private const char Separator = '|';
    private const int GridWidth = 384;
    private const int MaxImageWidth = 640;
    private const int MinImageWidth = 260;
    private const int TitleHeight = 44;
    private const int TextHeight = 56;

    public static readonly ItemToolTip Tooltip = new ItemToolTip();

    private readonly InboxMessage _message;
    private readonly int _bundleId;
    private MasBundleUnityView _bundle;
    private LotteryItemGrid _grid;

    private InboxGift(InboxMessage message, int bundleId)
    {
        _message = message;
        _bundleId = bundleId;
    }

    public static string CreateContent(int bundleId)
    {
        return Title + Separator + bundleId;
    }

    /// <summary>
    /// The gift of a message, null for all other messages
    /// </summary>
    public static InboxGift Create(InboxMessage message)
    {
        var view = message.MessageView;
        if (!view.HasAttachment || string.IsNullOrEmpty(view.ContentText)) return null;

        string prefix = Title + Separator;
        int bundleId;
        if (!view.ContentText.StartsWith(prefix) || !int.TryParse(view.ContentText.Substring(prefix.Length), out bundleId)) return null;

        return new InboxGift(message, bundleId);
    }

    /// <summary>
    /// True for the short text of a thread whose last message is a gift
    /// </summary>
    public static bool IsPreviewText(string text)
    {
        return !string.IsNullOrEmpty(text) && text.StartsWith(Title);
    }

    /// <summary>
    /// Draws the gift as big as the free height allows and returns the height it needs
    /// </summary>
    public int Draw(int y, int width, float freeHeight, string threadName)
    {
        // The bundles can arrive after the messages
        if (_bundle == null)
        {
            _bundle = MasBundleManager.Instance.AllItemBundles.FirstOrDefault(b => b.BundleView.Id == _bundleId);
            if (_bundle != null)
            {
                _grid = new LotteryItemGrid(_bundle.BundleView.BundleItemViews, 0, 0) { Show = true, HideEmptySlots = true };
                _grid.SetTooltip(Tooltip);
            }
        }

        GUI.Label(new Rect(0, y, width, 22), _message.IsMine ? "Gift sent" : Title, BlueStonez.label_interparkbold_18pt);
        GUI.color = new Color(1, 1, 1, 0.5f);
        GUI.Label(new Rect(0, y + 23, width, 14), _message.SentDateString, BlueStonez.label_interparkmed_11pt);
        GUI.color = Color.white;

        int height = TitleHeight;
        if (_bundle != null)
        {
            float aspect = _bundle.Image.Aspect;
            float imageHeight = Mathf.Min(Mathf.Clamp(width - 40, MinImageWidth, MaxImageWidth) * aspect, Mathf.Max(freeHeight - TitleHeight - TextHeight - 24, MinImageWidth * aspect));
            int frameWidth = (int)(imageHeight / aspect) + 6;
            int frameHeight = (int)imageHeight + 6;

            GUI.BeginGroup(new Rect((width - frameWidth) / 2, y + TitleHeight, frameWidth, frameHeight), BlueStonez.item_slot_large);
            {
                _bundle.Image.Draw(new Rect(3, 3, frameWidth - 6, frameHeight - 6));

                int gridWidth = Mathf.Min(frameWidth, GridWidth);
                _grid.Draw(new Rect((frameWidth - gridWidth) / 2, 0, gridWidth, frameHeight));
            }
            GUI.EndGroup();
            height += frameHeight;
        }

        GUI.Label(new Rect(0, y + height + 8, width, TextHeight - 16), GetText(threadName), BlueStonez.label_interparkbold_16pt);
        return height + TextHeight;
    }

    private string GetText(string threadName)
    {
        string bundle = _bundle != null ? "the " + _bundle.BundleView.Name + " bundle" : "a bundle";
        return _message.IsMine
            ? string.Format("You have gifted {0} {1}!", threadName, bundle)
            : string.Format("{0} has gifted you {1}!", _message.SenderName, bundle);
    }
}
