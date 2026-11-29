using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class DesktopTimerTests : Form
{
    private readonly string root, liveUrl;
    private readonly WebView2 browser = new WebView2 { Dock = DockStyle.Fill };
    private int failures;

    private DesktopTimerTests(string root, string liveUrl)
    {
        this.root = root;
        this.liveUrl = liveUrl;
        ShowInTaskbar = false; Opacity = 0; FormBorderStyle = FormBorderStyle.None;
        Width = 1920; Height = 1080; Controls.Add(browser);
        Shown += async delegate { await RunTests(); };
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        var form = new DesktopTimerTests(args[0], args.Length > 1 ? args[1] : "");
        Application.Run(form);
        return form.failures == 0 ? 0 : 1;
    }

    private async Task RunTests()
    {
        try
        {
            string folder = Path.Combine(root, "build", "desktop-timer-tests");
            string fixture = Path.Combine(folder, "fixture");
            Directory.CreateDirectory(Path.Combine(fixture, "events"));
            string html = @"<!doctype html><html><head><style>
              body { margin:0; background:#121813; }
              #board-layout-main { position:relative; grid-column:board-layout; }
              #board-layout-player-top, #board-layout-player-bottom { position:absolute; display:flex; }
              #board-layout-player-top { align-items:flex-end; }
              #board-layout-player-bottom { align-items:flex-start; }
              #board-layout-sidebar { grid-column:sidebar; }
              wc-chess-board { display:block; background:repeating-conic-gradient(#7c7772 0% 25%, #d8d4d0 0% 50%) 0 0 / 25% 25%; }
              .player-clock { position:relative; display:inline-flex; align-items:center; justify-content:center; width:178px; height:76px; border-radius:9px; }
              .clock-value { font-family:'Segoe UI',sans-serif; }
              .clock-black { background:#202c23; } .clock-white { background:#e9efe6; }
              .clock-player-turn::after { content:''; position:absolute; left:50%; transform:translateX(-50%); width:0; height:0; border-left:12px solid transparent; border-right:12px solid transparent; }
              .clock-top.clock-player-turn::after { bottom:100%; border-bottom:11px solid #202c23; }
              .clock-bottom.clock-player-turn::after { top:100%; border-top:11px solid #e9efe6; }
              </style></head><body class='board-layout events-redesign'>
              <div id='board-layout-main'>
              <div id='board-layout-player-top'><span id='black' class='player-clock clock-black clock-top clock-player-turn'><span class='clock-value'>1:39:10</span><div class='clock-remainder'></div></span></div>
              <div id='board-layout-player-bottom'><span id='white' class='player-clock clock-white clock-bottom'><span class='clock-value'>1:39:30</span><div class='clock-remainder'></div></span></div>
              <div id='board-layout-chessboard'><wc-chess-board></wc-chess-board></div></div>
              <div id='board-layout-sidebar'>
              <div class='game-sidebar-tab-moves-move-list'><div id='rows'>
                <div class='move-list-row' data-whole-move-number='1'>
                  <div class='node white-move main-line-ply' data-node='0-0'>e4</div>
                  <div class='node black-move main-line-ply' data-node='0-1'>e5</div>
                  <div class='time-white' data-time='400' data-ply='1'>40.0s</div><div class='time-black' data-time='300' data-ply='2'>30.0s</div>
                </div>
                <div class='move-list-row' data-whole-move-number='2'>
                  <div class='node white-move main-line-ply' data-node='0-2'>Nf3</div>
                  <div class='time-white' data-time='-100' data-ply='3'>-10.0s</div>
                </div></div></div></div></body></html>";
            File.WriteAllText(Path.Combine(fixture, "events", "test.html"), html, Encoding.UTF8);

            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(folder, "profile"));
            await browser.EnsureCoreWebView2Async(env);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("www.chess.com", fixture, CoreWebView2HostResourceAccessKind.Deny);
            var serializer = new JavaScriptSerializer();
            string bootstrap = File.ReadAllText(Path.Combine(root, "src", "bootstrap.js"))
                .Replace("__TABLET_CSS__", serializer.Serialize(File.ReadAllText(Path.Combine(root, "src", "tablet.css"))))
                .Replace("__TABLET_ENABLED__", "true").Replace("__INITIAL_VOLUME__", "100");
            string timer = File.ReadAllText(Path.Combine(root, "src", "desktop-timer.js"))
                .Replace("__TIMER_CSS__", serializer.Serialize(File.ReadAllText(Path.Combine(root, "src", "desktop-timer.css"))));
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(bootstrap);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(timer);
            var loaded = new TaskCompletionSource<bool>();
            browser.CoreWebView2.NavigationCompleted += delegate { loaded.TrySetResult(true); };
            browser.CoreWebView2.Navigate("https://www.chess.com/events/test.html");
            await loaded.Task;
            await Task.Delay(700);

            await Check("mid-turn reconstruction includes negative move times", Badge("black", "history", "0:20"));
            await Check("top timer is centered and clears the clock pointer", @"(() => { let b=document.querySelector('#black .chess-stage-desktop-timer'); let a=b.getBoundingClientRect(), c=b.parentElement.getBoundingClientRect(); return a.width>=110 && a.height>=42 && c.top-a.bottom>=17 && Math.abs((a.left+a.right-c.left-c.right)/2)<1 && a.left>=0; })()");
            await Check("Black's timer has a dark background and light text", TimerContrast("black", false));
            using (var image = File.Create(Path.Combine(folder, "timer-top.png")))
                await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
            await Run("document.querySelector('#black .clock-value').textContent='13:22';");
            await Task.Delay(650);
            await Check("hour-long timer fits within the player clock", "(() => { const b=document.querySelector('#black .chess-stage-desktop-timer'); return b && b.textContent==='1:26:08' && b.getBoundingClientRect().width<=b.parentElement.getBoundingClientRect().width; })()");
            await Run("window.originalRows=document.querySelector('#rows').innerHTML; document.querySelector('#black .clock-value').textContent='1:39:05';");
            await Task.Delay(650);
            await Check("timer follows the countdown", Badge("black", "history", "0:25"));
            await Task.Delay(1100);
            await Check("timer stops when the clock is paused", Badge("black", "history", "0:25"));
            await Run(@"document.querySelector('[data-whole-move-number=""2""]').insertAdjacentHTML('beforeend', '<div class=""node black-move main-line-ply"" data-node=""0-3"">Nc6</div><div class=""time-black"" data-ply=""4"" data-time=""250"">25.0s</div>');
              document.querySelector('#black').classList.remove('clock-player-turn');
              document.querySelector('#white .clock-value').textContent='1:39:23';
              document.querySelector('#white').classList.add('clock-player-turn');");
            await Task.Delay(650);
            await Check("next turn uses the last observed clock", Badge("white", "watched", "0:07"));
            await Check("bottom timer is centered and clears the clock pointer", @"(() => { let b=document.querySelector('#white .chess-stage-desktop-timer'); let a=b.getBoundingClientRect(), c=b.parentElement.getBoundingClientRect(); return a.top-c.bottom>=17 && Math.abs((a.left+a.right-c.left-c.right)/2)<1 && a.right<=innerWidth; })()");
            await Check("White's timer has a white background and dark text", TimerContrast("white", true));
            using (var image = File.Create(Path.Combine(folder, "timer-bottom.png")))
                await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
            await Check("played move keeps Chess.com's time", "document.querySelector('[data-whole-move-number=\"2\"] .time-black').textContent === '25.0s'");

            await Run(@"document.querySelector('#rows').innerHTML=window.originalRows;
              document.querySelector('#white').classList.remove('clock-player-turn');
              document.querySelector('#white .clock-value').textContent='1:39:30';
              document.querySelector('#black .clock-value').textContent='1:39:10';
              document.querySelector('#black').classList.add('clock-player-turn');
              document.querySelector('[data-whole-move-number=""1""] .time-white').remove();
              history.pushState({},'', '/events/missing');");
            await Task.Delay(650);
            await Check("missing history falls back to observed time", Badge("black", "partial", "0:00"));
            await Run("document.querySelector('#black .clock-value').textContent='1:39:07';");
            await Task.Delay(650);
            await Check("fallback follows the active clock", Badge("black", "partial", "0:03"));
            await Run(@"document.querySelector('[data-whole-move-number=""1""]').insertAdjacentHTML('beforeend', '<div class=""time-white"" data-time=""400"" data-ply=""1"">40.0s</div>');");
            await Task.Delay(650);
            await Check("recovered move history restores the full turn time", Badge("black", "history", "0:23"));

            await Run(@"let t=document.querySelector('[data-whole-move-number=""2""] .time-white'); t.removeAttribute('data-time'); t.textContent='−10.0s'; history.pushState({},'', '/events/text-negative');");
            await Task.Delay(650);
            await Check("negative displayed time also adds clock time", Badge("black", "history", "0:23"));

            // A snapshot of an actual Chess.com event: White has used 2,299 s,
            // Black 2,534 s, with 4,901 s and 3,381 s currently on the clocks.
            await Run(@"const whites=[4,10,11,16,75,38,11,7,7,73,1535,262,250];
              const blacks=[13,597,8,5,13,38,8,76,12,1540,182,42];
              document.querySelector('#rows').innerHTML=whites.map((w,i) => {
                const n=i+1, b=blacks[i];
                return '<div class=""move-list-row"" data-whole-move-number=""'+n+'"">'
                  +'<div class=""white-move main-line-ply"" data-node=""0-'+(i*2)+'"">w</div>'
                  +'<div class=""time-white"" data-ply=""'+(i*2+1)+'"" data-time=""'+(w*10)+'"">'+w+'s</div>'
                  +(b===undefined ? '' : '<div class=""black-move main-line-ply"" data-node=""0-'+(i*2+1)+'"">b</div>'
                  +'<div class=""time-black"" data-ply=""'+(i*2+2)+'"" data-time=""'+(b*10)+'"">'+b+'s</div>')+'</div>';
              }).join('');
              document.querySelector('#white .clock-value').textContent='1:21:41';
              document.querySelector('#black .clock-value').textContent='56:21';
              document.querySelector('#black .clock-remainder').style.width='47%';
              history.pushState({},'', '/events/live-snapshot');");
            await Task.Delay(650);
            await Check("real game snapshot reconstructs the current move", Badge("black", "history", "21:25"));

            await Run(@"document.querySelector('#rows').innerHTML=window.originalRows;
              let t=document.querySelector('[data-whole-move-number=""2""] .time-white'); t.setAttribute('data-time','100'); t.textContent='10.0s';
              document.querySelector('#white .clock-value').textContent='1:39:10'; document.querySelector('#black .clock-value').textContent='50:00';
              document.querySelector('#black .clock-remainder').style.width='75%'; history.pushState({},'', '/events/unequal');");
            await Task.Delay(650);
            await Check("unequal clock progress avoids an invented total", Badge("black", "partial", "0:00"));
            await Run("document.querySelector('#black .clock-value').textContent='51:00';");
            await Task.Delay(650);
            await Check("clock adjustment resets an unsafe baseline", Badge("black", "partial", "0:00"));

            await Run("document.querySelector('#black').classList.remove('clock-player-turn');");
            await Task.Delay(650);
            await Check("timer hides without an active clock", "!document.querySelector('.chess-stage-desktop-timer')");
            await Run("document.querySelector('#black').classList.add('clock-player-turn'); document.documentElement.classList.remove('chess-stage-tablet');");
            await Task.Delay(650);
            await Check("timer hides outside tablet mode", "!document.querySelector('.chess-stage-desktop-timer')");
            await Run("document.documentElement.classList.add('chess-stage-tablet'); document.querySelector('#black').classList.add('clock-result-visible');");
            await Task.Delay(650);
            await Check("timer hides when the game ends", "!document.querySelector('.chess-stage-desktop-timer')");
            if (!String.IsNullOrWhiteSpace(liveUrl)) await CheckLiveGame(folder);
        }
        catch (Exception e) { Console.WriteLine("FAIL desktop timer tests: " + e); failures++; }
        finally { Close(); }
    }

    private async Task CheckLiveGame(string folder)
    {
        browser.CoreWebView2.ClearVirtualHostNameToFolderMapping("www.chess.com");
        browser.CoreWebView2.IsMuted = true;
        var loaded = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>();
        browser.CoreWebView2.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e) { loaded.TrySetResult(e); };
        browser.CoreWebView2.Navigate(liveUrl);
        if (await Task.WhenAny(loaded.Task, Task.Delay(25000)) != loaded.Task)
            throw new InvalidOperationException("The public live game timed out in WebView2.");
        if (!loaded.Task.Result.IsSuccess)
            throw new InvalidOperationException("The public live game did not load in WebView2: " + loaded.Task.Result.WebErrorStatus);
        bool ready = false;
        for (int n = 0; n < 25; n++)
        {
            await Task.Delay(1000);
            string status = await browser.CoreWebView2.ExecuteScriptAsync("!!document.querySelector('.chess-stage-desktop-timer[data-source=history]')");
            if (status == "true") { ready = true; break; }
        }
        string details = await browser.CoreWebView2.ExecuteScriptAsync(@"(() => {
          const badge=document.querySelector('.chess-stage-desktop-timer');
          return {timer:badge && badge.textContent, source:badge && badge.dataset.source,
            active:document.querySelector('.player-clock.clock-player-turn .clock-value')?.textContent.trim(),
            moves:document.querySelectorAll('.move-list-row[data-whole-move-number]').length};
        })()");
        Console.WriteLine((ready ? "PASS " : "FAIL ") + "public live game reconstruction " + details);
        if (!ready) failures++;
        using (var image = File.Create(Path.Combine(folder, "live-game.png")))
            await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
    }

    private static string Badge(string id, string source, string value)
    {
        return "(() => { const b=document.querySelector('#" + id + " .chess-stage-desktop-timer'); return !!b && b.textContent === '" + value + "' && b.dataset.source === '" + source + "'; })()";
    }
    private static string TimerContrast(string id, bool lightBackground)
    {
        return "(() => { const b=document.querySelector('#" + id + " .chess-stage-desktop-timer'); if(!b) return false; const s=getComputedStyle(b); const rgb=x=>{const m=x.match(/rgb\\((\\d+),\\s*(\\d+),\\s*(\\d+)\\)/); return m ? +m[1]+ +m[2]+ +m[3] : -1;}; const bg=rgb(s.backgroundImage), fg=rgb(s.color); return " +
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
