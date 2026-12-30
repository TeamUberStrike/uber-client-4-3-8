
using Cmune.DataCenter.Common.Entities;

public class InboxMessage
{

    public InboxMessage(PrivateMessageView view, string senderName, string threadName)
    {
        MessageView = view;
        SenderName = senderName;
        Gift = InboxGift.Create(this, threadName);
    }

    #region Properties

    public bool IsMine
    {
        get { return MessageView.FromCmid == PlayerDataManager.Cmid; }
    }

    public bool IsAdmin
    {
        get { return MessageView.FromCmid == InboxThread.AdminCmid; }
    }

    public string Content
    {
        get { return Gift != null ? Gift.Text : MessageView.ContentText; }
    }

    public string SentDateString
    {
        get { return MessageView.DateSent.ToString("MMM") + " " + MessageView.DateSent.Day.ToString() + " at " + MessageView.DateSent.ToShortTimeString(); }
    }

    public string SenderName { get; private set; }

    public PrivateMessageView MessageView { get; private set; }

    /// <summary>
    /// Set when the message is a bundle that was given as a gift
    /// </summary>
    public InboxGift Gift { get; private set; }

    #endregion
}