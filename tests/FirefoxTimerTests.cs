using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class FirefoxTimerTests : Form
{
    private readonly string root;
    private readonly WebView2 browser = new WebView2 { Dock = DockStyle.Fill };
    private int failures;

    private FirefoxTimerTests(string root)
    {
        this.root = root;
        ShowInTaskbar = false; Opacity = 0; FormBorderStyle = FormBorderStyle.None;
        Width = 1920; Height = 1080; Controls.Add(browser);
        Shown += async delegate { await RunTests(); };
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        var form = new FirefoxTimerTests(args[0]);
        Application.Run(form);
        return form.failures == 0 ? 0 : 1;
    }

    private async Task RunTests()
    {
        try
        {
            string folder = Path.Combine(root, "build", "firefox-timer-tests");
            string fixture = Path.Combine(folder, "fixture");
            Directory.CreateDirectory(fixture);
            string html = @"<!doctype html><html class='chess-stage-tablet'><body class='board-layout events-redesign'>
              <div id='board-layout-player-top'><span id='black' class='player-clock clock-black clock-top'><span class='clock-value'>1:10:00</span></span></div>
              <div id='board-layout-player-bottom'><span id='white' class='player-clock clock-white clock-bottom clock-player-turn'><span class='clock-value'>1:30:00</span></span></div>
              <div class='game-sidebar-tab-moves-move-list'><div id='rows'>
                <div class='move-list-row' data-whole-move-number='11'>11.
                  <div class='node white-move main-line-ply' data-node='0-20'><span class='node-highlight-content'>Nc4</span></div>
                  <div class='node black-move main-line-ply' data-node='0-21'><span class='node-highlight-content selected'>b5</span></div>
                  <div class='time-white'>25m 35s</div><div class='time-black'>3m 2s</div>
                </div></div></div></body></html>";
            File.WriteAllText(Path.Combine(fixture, "fixture.html"), html, Encoding.UTF8);
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(folder, "profile"));
            await browser.EnsureCoreWebView2Async(env);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("www.chess.com", fixture, CoreWebView2HostResourceAccessKind.Deny);
            string scriptId = await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(root, "firefox", "live-timer.js")));
            var loaded = new TaskCompletionSource<bool>();
            browser.CoreWebView2.NavigationCompleted += delegate { loaded.TrySetResult(true); };
            browser.CoreWebView2.Navigate("https://www.chess.com/fixture.html");
            await loaded.Task;
            await Task.Delay(650);

            await Check("mid-turn opening shows only the timer", Badge("white", "SINCE OPEN", "0:00"));
            await Run("document.querySelector('#white .clock-value').textContent = '1:29:58';");
            await Task.Delay(650);
            await Check("timer follows the active clock", Badge("white", "SINCE OPEN", "0:02"));
            await Task.Delay(1100);
            await Check("timer does not advance while the clock is paused", Badge("white", "SINCE OPEN", "0:02"));

            await Run(@"document.querySelector('#rows').insertAdjacentHTML('beforeend', '<div class=""move-list-row"" data-whole-move-number=""12""><div class=""node white-move main-line-ply"" data-node=""0-22""><span class=""node-highlight-content"">a4</span></div><div class=""time-white"">4.0s</div></div>');
              document.querySelector('#white').classList.remove('clock-player-turn');
              document.querySelector('#black .clock-value').textContent = '1:09:55';
              document.querySelector('#black').classList.add('clock-player-turn');");
            await Task.Delay(650);
            await Check("turn switch uses the opponent's previous idle clock", Badge("black", "THINKING", "0:05"));
            await Check("played move keeps Chess.com's recorded time", "document.querySelector('[data-whole-move-number=\"12\"] .time-white').textContent === '4.0s' && !document.querySelector('#white .chess-stage-turn-timer')");

            await Run("document.querySelector('#black .clock-value').textContent = '1:09:45';");
            await Task.Delay(650);
            await Check("current move continues from its turn start", Badge("black", "THINKING", "0:15"));
            await Run(@"document.querySelector('[data-whole-move-number=""12""]').insertAdjacentHTML('beforeend', '<div class=""node black-move main-line-ply"" data-node=""0-23""><span class=""node-highlight-content"">b4</span></div><div class=""time-black"">15.0s</div>');
              document.querySelector('#black').classList.remove('clock-player-turn');
              document.querySelector('#white .clock-value').textContent = '1:29:50';
              document.querySelector('#white').classList.add('clock-player-turn');");
            await Task.Delay(650);
            await Check("next turn is measured from the prior clock", Badge("white", "THINKING", "0:08"));
            await Check("previous move time remains the site's value", "document.querySelector('[data-whole-move-number=\"12\"] .time-black').textContent === '15.0s'");

            await Run("document.querySelector('#white').classList.remove('clock-player-turn');");
            await Task.Delay(650);
            await Check("timer hides when no player clock is active", "document.querySelectorAll('.chess-stage-turn-timer').length === 0");
            await Run("document.querySelector('#white').classList.add('clock-player-turn');");
            await Task.Delay(650);
            await Check("resuming a paused turn retains the elapsed time", Badge("white", "THINKING", "0:08"));
            await Run("document.querySelector('#white .clock-value').textContent = '1:59:50';");
            await Task.Delay(650);
            await Check("clock corrections do not produce a fabricated time", Badge("white", "SINCE UPDATE", "0:00"));

            await Run("document.documentElement.classList.remove('chess-stage-tablet');");
            await Task.Delay(650);
            await Check("timer is removed when tablet view is disabled", "document.querySelectorAll('.chess-stage-turn-timer').length === 0");
            await Run("document.documentElement.classList.add('chess-stage-tablet'); document.querySelector('#white').classList.add('clock-result-visible');");
            await Task.Delay(650);
            await Check("finished games show no running timer", "document.querySelectorAll('.chess-stage-turn-timer').length === 0");

            await Run(@"document.querySelector('#rows').innerHTML = '<div class=""move-list-row"" data-whole-move-number=""1"">'
                + '<div class=""white-move main-line-ply"" data-node=""0-0"">e4</div><div class=""black-move main-line-ply"" data-node=""0-1"">e5</div>'
                + '<div class=""time-white"" data-ply=""1"" data-time=""400"">40s</div><div class=""time-black"" data-ply=""2"" data-time=""300"">30s</div></div>'
                + '<div class=""move-list-row"" data-whole-move-number=""2""><div class=""white-move main-line-ply"" data-node=""0-2"">Nf3</div>'
                + '<div class=""time-white"" data-ply=""3"" data-time=""-100"">-10.0s</div></div>';
              document.querySelector('#white').classList.remove('clock-result-visible','clock-player-turn');
              document.querySelector('#white .clock-value').textContent='1:39:30';
              document.querySelector('#black .clock-value').textContent='1:39:10';
              document.querySelector('#black').classList.add('clock-player-turn');
              history.pushState({}, '', '/events/reconstructed');");
            await Task.Delay(650);
            await Check("mid-turn history includes added clock time", Badge("black", "history", "0:20"));
            await Run(@"const t=document.querySelector('[data-whole-move-number=""2""] .time-white'); t.removeAttribute('data-time'); t.textContent='−10.0s'; history.pushState({}, '', '/events/text-negative');");
            await Task.Delay(650);
            await Check("negative displayed move time adds to the clock", Badge("black", "history", "0:20"));
            await Run(@"document.querySelector('[data-whole-move-number=""1""] .time-white').remove(); history.pushState({}, '', '/events/gap');");
            await Task.Delay(650);
            await Check("missing history falls back to observed time", Badge("black", "partial", "0:00"));
            await Run(@"document.querySelector('[data-whole-move-number=""1""]').insertAdjacentHTML('beforeend', '<div class=""time-white"" data-ply=""1"" data-time=""400"">40s</div>');");
            await Task.Delay(650);
            await Check("restored history recovers the full move time", Badge("black", "history", "0:20"));

            browser.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(scriptId);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("fixture.chess.com", root, CoreWebView2HostResourceAccessKind.Deny);
            var fixtureLoaded = new TaskCompletionSource<bool>();
            browser.CoreWebView2.NavigationCompleted += delegate { fixtureLoaded.TrySetResult(true); };
            browser.CoreWebView2.Navigate("https://fixture.chess.com/tests/firefox-fixture.html");
            await fixtureLoaded.Task;
            await Task.Delay(1400);
            await Check("White's timer is centered and clears the clock pointer", @"(() => { const b=document.querySelector('.clock-white .chess-stage-turn-timer'); if (!b) return false; const r=b.getBoundingClientRect(); const c=b.parentElement.getBoundingClientRect(); return r.width>=110 && r.height>=42 && r.top-c.bottom>=17 && Math.abs((r.left+r.right-c.left-c.right)/2)<1 && r.right<=innerWidth && r.bottom<=innerHeight; })()");
            await Check("White's timer is light with dark text", TimerContrast("white", true));
            using (var image = File.Create(Path.Combine(root, "build", "firefox-timer-fixture.png")))
                await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
            await Run(@"document.querySelector('[data-whole-move-number=""25""]').insertAdjacentHTML('afterend', '<div class=""move-list-row"" data-whole-move-number=""26""><div class=""white-move main-line-ply"" data-node=""0-50"">Re1</div></div>');
              document.querySelector('.clock-white').classList.remove('clock-player-turn'); document.querySelector('.clock-black').classList.add('clock-player-turn');");
            await Task.Delay(650);
            await Check("Black's timer is dark with light text", TimerContrast("black", false));
            await Check("Black's timer is centered and clears the clock pointer", @"(() => { const b=document.querySelector('.clock-black .chess-stage-turn-timer'); if(!b) return false; const r=b.getBoundingClientRect(), c=b.parentElement.getBoundingClientRect(); return c.top-r.bottom>=17 && Math.abs((r.left+r.right-c.left-c.right)/2)<1 && r.left>=0; })()");
            using (var image = File.Create(Path.Combine(root, "build", "firefox-timer-fixture-black.png")))
                await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
        }
        catch (Exception e) { Console.WriteLine("FAIL Firefox timer tests: " + e); failures++; }
        finally { Close(); }
    }

    private static string Badge(string id, string label, string value)
    {
        string source = label == "THINKING" ? "watched" : (label == "SINCE OPEN" || label == "SINCE UPDATE") ? "partial" : label;
        return "(() => { const b=document.querySelector('#" + id + " .chess-stage-turn-timer'); return !!b && b.children.length === 0 && b.textContent === '" + value + "' && b.dataset.source === '" + source + "'; })()";
    }
    private static string TimerContrast(string color, bool lightBackground)
    {
        return "(() => { const b=document.querySelector('.clock-" + color + " .chess-stage-turn-timer'); if(!b) return false; const s=getComputedStyle(b); const rgb=x=>{const m=x.match(/rgb\\((\\d+),\\s*(\\d+),\\s*(\\d+)\\)/); return m ? +m[1]+ +m[2]+ +m[3] : -1;}; const bg=rgb(s.backgroundImage), fg=rgb(s.color); return " +
            (lightBackground ? "bg>600 && fg>=0 && fg<250" : "bg>=0 && bg<250 && fg>600") + "; })()";
    }
    private async Task Run(string script)
    {
        string result = await browser.CoreWebView2.ExecuteScriptAsync("(function(){try{" + script + "\n;return 'ok';}catch(e){return 'ERROR: '+e;}})()");
        if (result != "\"ok\"") throw new InvalidOperationException("Fixture update failed: " + result);
    }
    private async Task Check(string label, string expression)
    {
        bool passed = await browser.CoreWebView2.ExecuteScriptAsync(expression) == "true";
        Console.WriteLine((passed ? "PASS " : "FAIL ") + label);
        if (!passed) failures++;
    }
}
