using System.Linq;
using UnityEngine;

/// <summary>
/// A bundle somebody gave as a gift. The server sends it as a private message from the giver with HasAttachment
/// set and the text of <see cref="CreateContent"/>. Players can not set HasAttachment, so nobody can fake a gift
/// by writing the text.
/// </summary>
public class InboxGift
{
    public const string Title = "You have received a gift";
    public const int CardHeight = 180;

    private const char Separator = '|';
    private const string AnsweredKey = "GiftAnswered_";

    private static readonly Color CardColor = new Color(0.098f, 0.110f, 0.145f);
    private static readonly Color CardHoverColor = new Color(0.125f, 0.145f, 0.190f);
    private static readonly Color BorderColor = new Color(0.190f, 0.220f, 0.280f);
    private static readonly Color BadgeColor = new Color(0.085f, 0.160f, 0.270f);
    private static readonly Color BadgeTextColor = new Color(0.300f, 0.680f, 1.000f);
    private static readonly Color AccentColor = new Color(0.300f, 0.850f, 1.000f);
    private static readonly Color GreyColor = new Color(0.580f, 0.640f, 0.710f);

    private static Texture2D _box;
    private static Texture2D _senderIcon;
    private static Texture2D _targetIcon;

    private readonly InboxMessage _message;
    private readonly int _bundleId;
    private readonly string _threadName;
    private MasBundleUnityView _bundle;
    private bool _isAnswered;

    private InboxGift(InboxMessage message, int bundleId, string threadName)
    {
        _message = message;
        _bundleId = bundleId;
        _threadName = threadName;
        IsSeen = message.MessageView.IsRead;
        _isAnswered = !IsPreview && PlayerPrefs.HasKey(AnsweredKey + message.MessageView.PrivateMessageId);
    }

    public string SenderName { get { return _message.SenderName; } }
    public int ThreadId { get { return _message.MessageView.FromCmid; } }

    /// <summary>
    /// True after the gift was opened for the first time
    /// </summary>
    public bool IsSeen { get; set; }

    /// <summary>
    /// True after the gift was accepted or declined
    /// </summary>
    public bool IsAnswered { get { return _isAnswered; } }

    private bool IsPreview { get { return ThreadId == InboxThread.GiftPreviewCmid; } }

    /// <summary>
    /// The bundle of the gift, null while the bundles are not loaded or when it does not exist anymore
    /// </summary>
    public MasBundleUnityView Bundle
    {
        get
        {
            if (_bundle == null) _bundle = MasBundleManager.Instance.AllItemBundles.FirstOrDefault(b => b.BundleView.Id == _bundleId);
            return _bundle;
        }
    }

    /// <summary>
    /// The gift as a sentence
    /// </summary>
    public string Text
    {
        get
        {
            return _message.IsMine
                ? string.Format("You have gifted {0} {1}", _threadName, BundleText)
                : string.Format("{0} has gifted you {1}", SenderName, BundleText);
        }
    }

    public string BundleText
    {
        get { return Bundle != null ? "the " + Bundle.BundleView.Name + " bundle!" : "a bundle!"; }
    }

    public static string CreateContent(int bundleId)
    {
        return Title + Separator + bundleId;
    }

    /// <summary>
    /// The gift of a message, null for all other messages
    /// </summary>
    public static InboxGift Create(InboxMessage message, string threadName)
    {
        var view = message.MessageView;
        if (!view.HasAttachment || string.IsNullOrEmpty(view.ContentText)) return null;

        string prefix = Title + Separator;
        int bundleId;
        if (!view.ContentText.StartsWith(prefix) || !int.TryParse(view.ContentText.Substring(prefix.Length), out bundleId)) return null;

        return new InboxGift(message, bundleId, threadName);
    }

    /// <summary>
    /// True for the short text of a thread whose last message is a gift
    /// </summary>
    public static bool IsPreviewText(string text)
    {
        return !string.IsNullOrEmpty(text) && text.StartsWith(Title);
    }

    /// <summary>
    /// Remembered on this computer for as long as the server has no call for it
    /// </summary>
    public void SetAnswered()
    {
        _isAnswered = true;
        if (!IsPreview) PlayerPrefs.SetInt(AnsweredKey + _message.MessageView.PrivateMessageId, 1);
    }

    /// <summary>
    /// Draws the gift for the list of messages, true when it was clicked
    /// </summary>
    public bool DrawCard(Rect rect)
    {
        if (_box == null)
        {
            _box = Resources.Load<Texture2D>("Inbox/GiftBox");
            _senderIcon = Resources.Load<Texture2D>("Inbox/GiftSender");
            _targetIcon = Resources.Load<Texture2D>("Inbox/GiftTarget");
        }

        bool isHovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        bool isClicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);

        DrawRounded(rect, isHovered ? CardHoverColor : CardColor, 0, 14);
        DrawRounded(rect, isHovered ? AccentColor : BorderColor, 1, 14);

        GUI.BeginGroup(rect);
        {
            const int border = 12;
            const int textLeft = 126;
            float textWidth = rect.width - textLeft - border;

            var badge = new GUIContent("INCOMING GIFT");
            var badgeRect = new Rect(border, 10, BlueStonez.label_interparkbold_11pt.CalcSize(badge).x + 18, 20);
            DrawRounded(badgeRect, BadgeColor, 0, 10);
            DrawText(badgeRect, badge, BlueStonez.label_interparkbold_11pt, BadgeTextColor);

            var notification = new GUIContent("NEW NOTIFICATION");
            if (!IsSeen && badgeRect.xMax + BlueStonez.label_interparkmed_11pt_right.CalcSize(notification).x + 2 * border < rect.width)
            {
                DrawText(new Rect(0, 10, rect.width - border, 20), notification, BlueStonez.label_interparkmed_11pt_right, GreyColor);
            }

            GUI.DrawTexture(new Rect(border, 34, 106, 106), _box, ScaleMode.ScaleToFit);

            var title = new GUIContent(Title + "!");
            GUIStyle titleStyle = BlueStonez.label_interparkbold_18pt_left;
            if (titleStyle.CalcSize(title).x > textWidth) titleStyle = BlueStonez.label_interparkbold_16pt_left;
            if (titleStyle.CalcSize(title).x > textWidth) titleStyle = BlueStonez.label_interparkbold_13pt_left;
            if (titleStyle.CalcSize(title).x > textWidth) titleStyle = BlueStonez.label_interparkbold_11pt_left;
            DrawText(new Rect(textLeft, 48, textWidth, 24), title, titleStyle, Color.white);

            GUI.DrawTexture(new Rect(textLeft, 80, 14, 14), _senderIcon, ScaleMode.ScaleToFit, true, 0, AccentColor, 0, 0);
            DrawText(new Rect(textLeft + 20, 77, textWidth - 20, 20), new GUIContent(SenderName), BlueStonez.label_interparkbold_16pt_left, Color.white);
            DrawText(new Rect(textLeft, 104, textWidth, 20), new GUIContent("CLICK TO VIEW"), BlueStonez.label_interparkbold_13pt_left, AccentColor);

            GUI.DrawTexture(new Rect(border, 147, rect.width - 2 * border, 1), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, BorderColor, 0, 0);
            DrawText(new Rect(border, 153, rect.width - 2 * border - 20, 20), new GUIContent("GIFT DELIVERY SYSTEM"), BlueStonez.label_interparkmed_11pt_left, GreyColor);
            GUI.DrawTexture(new Rect(rect.width - border - 16, 155, 16, 16), _targetIcon, ScaleMode.ScaleToFit, true, 0, AccentColor, 0, 0);
        }
        GUI.EndGroup();

        return isClicked;
    }

    private static void DrawRounded(Rect rect, Color color, float borderWidth, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, borderWidth, radius);
    }

    private static void DrawText(Rect rect, GUIContent text, GUIStyle style, Color color)
    {
        Color styleColor = style.normal.textColor;
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
        style.normal.textColor = styleColor;
    }
}
