using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class MoveHistoryTests : Form
{
    private readonly string cssPath, bootstrapPath, profilePath, fixturePath;
    private readonly WebView2 browser;
    private int failures;

    private MoveHistoryTests(string[] args)
    {
        cssPath = args[0]; bootstrapPath = args[1]; profilePath = args[2]; fixturePath = args[3];
        ShowInTaskbar = false; Opacity = 0; FormBorderStyle = FormBorderStyle.None;
        Width = 1500; Height = 900;
        browser = new WebView2 { Dock = DockStyle.Fill };
        Controls.Add(browser);
        Shown += async delegate { await RunTests(); };
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        var form = new MoveHistoryTests(args);
        Application.Run(form);
        return form.failures == 0 ? 0 : 1;
    }

    private async Task RunTests()
    {
        try
        {
            Directory.CreateDirectory(fixturePath);
            var html = new StringBuilder("<!doctype html><html><head><style>" +
                ".move-list-row{position:relative}.main-line-ply{position:absolute}" +
                "</style></head><body class='board-layout events-redesign'>" +
                "<div id='move-list' class='game-sidebar-tab-moves-move-list' style='width:600px;height:300px'>" +
                "<div><div class='events-move-list-wrapper-opening'><div class='eco-opening-panel'><span class='eco-opening-name'>Opening</span></div></div>" +
                "<wc-events-move-list><div id='rows'>");
            for (int n = 1; n <= 6; n++)
                html.Append(Row(n, n == 6));
            html.Append("</div></wc-events-move-list></div></div>" +
                "<div class='game-sidebar-footer-component'><button aria-label='Reload Board'>Reload</button></div></body></html>");
            File.WriteAllText(Path.Combine(fixturePath, "fixture.html"), html.ToString(), Encoding.UTF8);

            var environment = await CoreWebView2Environment.CreateAsync(null, profilePath);
            await browser.EnsureCoreWebView2Async(environment);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("www.chess.com", fixturePath, CoreWebView2HostResourceAccessKind.Deny);
            string script = File.ReadAllText(bootstrapPath)
                .Replace("__TABLET_CSS__", new JavaScriptSerializer().Serialize(File.ReadAllText(cssPath)))
                .Replace("__TABLET_ENABLED__", "true").Replace("__INITIAL_VOLUME__", "100")
                .Replace("const CLOCK_RECOVERY_DELAY_MS = 15000;", "const CLOCK_RECOVERY_DELAY_MS = 80;")
                .Replace("const CLOCK_RECOVERY_RETRY_MS = 45000;", "const CLOCK_RECOVERY_RETRY_MS = 180;");
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(script);
            var loaded = new TaskCompletionSource<bool>();
            browser.CoreWebView2.NavigationCompleted += delegate { loaded.TrySetResult(true); };
            browser.CoreWebView2.Navigate("https://www.chess.com/fixture.html");
            await loaded.Task;
            await Task.Delay(250);

            await Check("initial selection shows last three rows", FullyVisible("4,5,6"));
            await Check("last row has a clear gap above the footer", "(() => { const l = document.querySelector('#move-list').getBoundingClientRect(), r = document.querySelector('[data-whole-move-number=\"6\"]').getBoundingClientRect(); return l.bottom - r.bottom >= 10; })()");
            await Check("last move times remain inside the row", "(() => { const r = document.querySelector('[data-whole-move-number=\"6\"]'), b = r.getBoundingClientRect(); return [...r.querySelectorAll('.time-white,.time-black')].every(t => { const x = t.getBoundingClientRect(); return x.height > 0 && x.top >= b.top && x.bottom <= b.bottom - 2; }); })()");
            await Run("window.testInitialScroll = document.querySelector('#move-list').scrollTop;");
            await Select(5);
            await Check("selection inside view does not move history", "document.querySelector('#move-list').scrollTop === window.testInitialScroll");
            await Select(3);
            await Check("earlier selection stays below opening with later moves visible", FullyVisible("3,4,5"));
            await Run("window.reviewScroll = document.querySelector('#move-list').scrollTop; document.querySelector('#rows').insertAdjacentHTML('beforeend', " + new JavaScriptSerializer().Serialize(Row(7, false)) + ");");
            await Task.Delay(120);
            await Check("new move does not pull a reviewed position forward", "document.querySelector('#move-list').scrollTop === window.reviewScroll && document.querySelector('[data-whole-move-number=\"3\"] .selected') !== null");
            await Select(7);
            await Check("return to live shows newest rows", FullyVisible("5,6,7"));
            await Run("document.querySelector('#move-list').scrollTop = 0;");
            await Task.Delay(150);
            await Check("manual scrolling is not overridden", "document.querySelector('#move-list').scrollTop === 0");

            await Run(@"window.refreshCount = 0; window.recoverMode = 'fill';
                document.querySelector('[aria-label=""Reload Board""]').addEventListener('click', () => {
                    window.refreshCount++;
                    if (window.recoverMode !== 'fill') return;
                    document.querySelectorAll('.move-list-row[data-whole-move-number]').forEach(row => {
                        for (const [side, timeClass] of [['white-move','time-white'], ['black-move','time-black']]) {
                            if (!row.querySelector('.' + side) || row.querySelector('.' + timeClass)) continue;
                            const time = document.createElement('div'); time.className = timeClass;
                            time.setAttribute('data-move-list-el', 'timestamp'); time.textContent = '3m 46s'; row.appendChild(time);
                        }
                    });
                });");
            await Run("document.querySelector('[data-whole-move-number=\"7\"] .time-black').remove();" +
                "document.querySelectorAll('.node-highlight-content.selected').forEach(n => n.classList.remove('selected'));" +
                "document.querySelector('[data-whole-move-number=\"7\"] .black-move .node-highlight-content').classList.add('selected');");
            await Check("missing time shows a placeholder", "getComputedStyle(document.querySelector('[data-whole-move-number=\"7\"]'), '::after').content === '\"—\"'");
            await Task.Delay(300);
            await Check("missing live time is refreshed from the site", "window.refreshCount === 1 && document.querySelector('[data-whole-move-number=\"7\"] .time-black').textContent === '3m 46s'");
            await Check("placeholder disappears when the time arrives", "getComputedStyle(document.querySelector('[data-whole-move-number=\"7\"]'), '::after').content !== '\"—\"'");
            await Check("refresh retains the live selection", "document.querySelector('[data-whole-move-number=\"7\"] .black-move .selected') !== null");
            await Run("document.querySelector('[data-whole-move-number=\"7\"] .time-white').remove();");
            await Task.Delay(30);
            await Run("document.querySelector('[data-whole-move-number=\"7\"]').insertAdjacentHTML('beforeend', '<div class=\"time-white\">12s</div>');");
            await Task.Delay(180);
            await Check("a time arriving on its own cancels the refresh", "window.refreshCount === 1 && document.querySelector('[data-whole-move-number=\"7\"] .time-white').textContent === '12s'");

            await Select(5);
            await Run("document.querySelector('#rows').insertAdjacentHTML('beforeend', " + new JavaScriptSerializer().Serialize(Row(8, false)) + "); document.querySelector('[data-whole-move-number=\"8\"] .time-black').remove();");
            await Task.Delay(250);
            await Check("reviewing an earlier move defers refresh", "window.refreshCount === 1 && document.querySelector('[data-whole-move-number=\"5\"] .selected') !== null");
            for (int n = 9; n <= 11; n++)
                await Run("document.querySelector('#rows').insertAdjacentHTML('beforeend', " + new JavaScriptSerializer().Serialize(Row(n, false)) + ");");
            await Task.Delay(100);
            await SelectSide(11, "black-move");
            await Task.Delay(300);
            await Check("returning to live recovers an older pending gap", "window.refreshCount === 2 && document.querySelector('[data-whole-move-number=\"8\"] .time-black').textContent === '3m 46s'");

            await Run("document.querySelectorAll('.time-white,.time-black').forEach(t => t.remove()); document.querySelector('#rows').insertAdjacentHTML('beforeend', " + new JavaScriptSerializer().Serialize(Row(12, false)) + "); document.querySelectorAll('[data-whole-move-number=\"12\"] .time-white,[data-whole-move-number=\"12\"] .time-black').forEach(t => t.remove());");
            await SelectSide(12, "black-move");
            await Task.Delay(280);
            await Check("events without any clock data are not repeatedly refreshed", "window.refreshCount === 2");

            await Run("window.recoverMode = 'none'; document.querySelectorAll('#rows .move-list-row:not([data-whole-move-number=\"12\"])').forEach(r => r.remove()); document.querySelector('[data-whole-move-number=\"12\"]').insertAdjacentHTML('beforeend', '<div class=\"time-white\">10s</div>');");
            await Task.Delay(800);
            await Check("unavailable clock data has bounded retries", "window.refreshCount === 4");
            await Task.Delay(400);
            await Check("bounded retries do not continue indefinitely", "window.refreshCount === 4");
        }
        catch (Exception error)
        {
            Console.WriteLine("FAIL move history test: " + error);
            failures++;
        }
        finally { Close(); }
    }

    private static string Row(int n, bool selected)
    {
        return "<div class='main-line-row move-list-row' data-whole-move-number='" + n + "'>" + n +
            ". <div data-node='0-" + (n * 2 - 2) + "' class='node white-move main-line-ply'><span class='node-highlight-content" +
            (selected ? " selected" : "") + "'>e4</span></div><div data-node='0-" + (n * 2 - 1) +
            "' class='node black-move main-line-ply'><span class='node-highlight-content'>e5</span></div>" +
            "<div class='time-white'>10s</div><div class='time-black'>20s</div></div>";
    }

    private static string FullyVisible(string expected)
    {
        return "(() => { const l = document.querySelector('#move-list'), o = l.querySelector('.events-move-list-wrapper-opening');" +
            "const top = o.getBoundingClientRect().bottom, bottom = l.getBoundingClientRect().bottom - parseFloat(getComputedStyle(l).paddingBottom);" +
            "return [...l.querySelectorAll('[data-whole-move-number]')].filter(r => { const b = r.getBoundingClientRect(); return b.top >= top - 1 && b.bottom <= bottom + 1; }).map(r => r.dataset.wholeMoveNumber).join(',') === '" + expected + "'; })()";
    }

    private async Task Select(int number)
    {
        await SelectSide(number, "white-move");
    }

    private async Task SelectSide(int number, string side)
    {
        await Run("document.querySelectorAll('.node-highlight-content.selected').forEach(n => n.classList.remove('selected'));" +
            "document.querySelector('[data-whole-move-number=\"" + number + "\"] ." + side + " .node-highlight-content').classList.add('selected');");
        await Task.Delay(150);
    }

    private async Task Run(string script) { await browser.CoreWebView2.ExecuteScriptAsync(script); }
    private async Task Check(string label, string expression)
    {
        bool passed = await browser.CoreWebView2.ExecuteScriptAsync(expression) == "true";
        Console.WriteLine((passed ? "PASS " : "FAIL ") + label);
        if (!passed) failures++;
    }
}
