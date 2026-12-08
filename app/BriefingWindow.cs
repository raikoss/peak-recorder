using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PeakRecorder;

/// <summary>
/// Turn 3a: full-window pre-match briefing, shown when a match is found
/// (opponent known, stage striking underway). Characters are usually picked
/// after the window opens, so it re-renders whenever the store changes in a
/// way that affects what it shows (detected characters, their plans).
/// </summary>
internal sealed class BriefingWindow : Form
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly string _opponent;
    private readonly string? _matchRecordId; // null = preview, no live match
    private readonly Store _store;
    private string? _shownHtml;

    public BriefingWindow(string opponent, string? matchRecordId, Store store)
    {
        _opponent = opponent;
        _matchRecordId = matchRecordId;
        _store = store;

        Text = "PeakRecorder — Match Found";
        ClientSize = new Size(1040, 740);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0x10, 0x14, 0x26);
        Icon = AppIcons.App;
        Controls.Add(_web);

        _store.Changed += OnStoreChanged;
        FormClosed += (_, _) => _store.Changed -= OnStoreChanged;

        _ = InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            var env = await BriefingRuntime.GetEnvironmentAsync();
            await _web.EnsureCoreWebView2Async(env);
            _web.CoreWebView2.WebMessageReceived += (_, e) =>
            {
                if (e.TryGetWebMessageAsString() == "close") Close();
            };
            Render();
        }
        catch (Exception ex)
        {
            Log.Write($"BriefingWindow WebView2 init failed: {ex.Message}");
            Close();
        }
    }

    // Store events fire on whatever thread mutated the store.
    private void OnStoreChanged()
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(Render); }
        catch (InvalidOperationException) { } // closing
    }

    private void Render()
    {
        if (IsDisposed || _web.CoreWebView2 == null) return;
        var data = _store.Snapshot();
        var match = _matchRecordId == null ? null : data.Matches.Find(m => m.Id == _matchRecordId);
        var html = BriefingHtml.Full(_opponent, data, match?.MyCharacter, match?.OpponentCharacter);
        // Most store changes (notes, scores) don't change what's shown here;
        // only re-navigate when the page actually differs, to avoid flicker.
        if (html == _shownHtml) return;
        _shownHtml = html;
        _web.CoreWebView2.NavigateToString(html);
    }
}
