using System;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class TabletLayoutTests : Form
{
    private readonly string cssPath;
    private readonly string profilePath;
    private readonly WebView2 browser;
    private int failures;

    private TabletLayoutTests(string cssPath, string profilePath)
    {
        this.cssPath = cssPath;
        this.profilePath = profilePath;
        ShowInTaskbar = false;
        Opacity = 0;
        FormBorderStyle = FormBorderStyle.None;
        Width = 1500;
        Height = 900;
        browser = new WebView2 { Dock = DockStyle.Fill };
        Controls.Add(browser);
        Shown += async delegate { await RunTests(); };
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        var form = new TabletLayoutTests(args[0], args[1]);
        Application.Run(form);
        return form.failures == 0 ? 0 : 1;
    }

    private async Task RunTests()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, profilePath);
            await browser.EnsureCoreWebView2Async(environment);
            string css = File.ReadAllText(cssPath);
            string html = "<!doctype html><html class='chess-stage-tablet'><head><style>.move-list-row{position:relative}.main-line-ply,.clock-bar{position:absolute}</style><style>" + css +
                "</style></head><body class='board-layout events-redesign'><div id='move-list' class='game-sidebar-tab-moves-move-list' style='width:600px;height:300px'>" +
                "<div><div class='events-move-list-wrapper-opening'><div class='eco-opening-panel'><span class='eco-opening-name'>Opening name</span></div></div><wc-events-move-list><div id='rows'></div></wc-events-move-list></div></div></body></html>";
            var loaded = new TaskCompletionSource<bool>();
            browser.CoreWebView2.NavigationCompleted += delegate { loaded.TrySetResult(true); };
            browser.CoreWebView2.NavigateToString(html);
            await loaded.Task;

            string script = @"(() => {
                const rows = document.querySelector('#rows');
                const list = document.querySelector('#move-list');
                const opening = document.querySelector('.events-move-list-wrapper-opening');
                const result = [];
                function visible() {
                    return [...rows.querySelectorAll('[data-whole-move-number]')]
                        .filter(row => getComputedStyle(row).display !== 'none')
                        .map(row => row.dataset.wholeMoveNumber).join(',');
                }
                function add(n) {
                    const row = document.createElement('div');
                    row.className = 'main-line-row move-list-row';
                    row.dataset.wholeMoveNumber = n;
                    row.innerHTML = n + '.<div class=""node white-move main-line-ply""><span class=""node-highlight-content"">e4</span></div><div class=""node black-move main-line-ply""><span class=""node-highlight-content"">e5</span></div><div class=""time-white"">1m 29s</div><div class=""time-black"">11.0s</div>';
                    rows.appendChild(row);
                }
                function select(n, side) {
                    rows.querySelectorAll('.selected').forEach(node => node.classList.remove('selected'));
                    if (n) rows.querySelector('[data-whole-move-number=""' + n + '""] .' + side + ' .node-highlight-content').classList.add('selected');
                }
                function check(label, expected) {
                    const actual = visible();
                    result.push({ label, expected, actual, passed: actual === expected });
                }
                for (const variant of ['', 'toggle-timestamps']) {
                    rows.className = variant;
                    rows.innerHTML = '';
                    for (let n = 1; n <= 5; n++) add(n);
                    select(5, 'black-move');
                    check((variant || 'without timestamps') + ': full history remains available', '1,2,3,4,5');
                    select(3, 'black-move');
                    check((variant || 'without timestamps') + ': reviewing keeps surrounding moves', '1,2,3,4,5');
                    add(6);
                    check((variant || 'without timestamps') + ': new move remains available', '1,2,3,4,5,6');
                    list.scrollTop = list.scrollHeight;
                    const bounds = list.getBoundingClientRect();
                    const top = opening.getBoundingClientRect().bottom;
                    const bottom = bounds.bottom - parseFloat(getComputedStyle(list).paddingBottom);
                    const complete = [...rows.children].filter(row => {
                        const box = row.getBoundingClientRect();
                        return box.top >= top - 1 && box.bottom <= bottom + 1;
                    }).map(row => row.dataset.wholeMoveNumber).join(',');
                    const fourth = rows.children[3].getBoundingClientRect();
                    result.push({label: (variant || 'without timestamps') + ': three complete rows fit', expected: '4,5,6', actual: complete + ' [list=' + bounds.top + ',' + bounds.bottom + ' opening=' + top + ' row4=' + fourth.top + ',' + fourth.bottom + ' scroll=' + list.scrollTop + ']', passed: complete === '4,5,6'});
                    const time = rows.querySelector('.time-white');
                    const timeStyle = getComputedStyle(time);
                    result.push({label: (variant || 'without timestamps') + ': move time is visible', expected: 'visible', actual: timeStyle.display + ' ' + timeStyle.color, passed: timeStyle.display !== 'none' && timeStyle.color !== 'rgba(0, 0, 0, 0)'});
                    result.push({label: (variant || 'without timestamps') + ': opening stays visible', expected: 'sticky', actual: getComputedStyle(opening).position, passed: getComputedStyle(opening).position === 'sticky'});
                    document.documentElement.classList.remove('chess-stage-tablet');
                    check((variant || 'without timestamps') + ': tablet off', '1,2,3,4,5,6');
                    document.documentElement.classList.add('chess-stage-tablet');
                    document.body.classList.add('standard-layout');
                    check((variant || 'without timestamps') + ': standard page', '1,2,3,4,5,6');
                    document.body.classList.remove('standard-layout');
                    rows.innerHTML = '';
                    add(1);
                    check((variant || 'without timestamps') + ': one move', '1');
                }
                const engine = document.createElement('div');
                engine.className = 'evaluation-lines-lines';
                engine.innerHTML = '<div class=""evaluation-lines-component""><button class=""evaluation-lines-more"">more</button>1</div><div class=""evaluation-lines-component"">2</div><div class=""evaluation-lines-component"">3</div>';
                document.body.appendChild(engine);
                const visibleLines = () => [...engine.children].filter(line => getComputedStyle(line).display !== 'none').length;
                let actual = visibleLines();
                result.push({label: 'tablet shows two engine lines', expected: '2', actual: String(actual), passed: actual === 2});
                engine.firstElementChild.classList.add('evaluation-lines-open');
                let openStyle = getComputedStyle(engine.firstElementChild);
                result.push({label: 'expanded analysis wraps and scrolls', expected: 'normal auto', actual: openStyle.whiteSpace + ' ' + openStyle.overflowY, passed: openStyle.whiteSpace === 'normal' && openStyle.overflowY === 'auto'});
                engine.firstElementChild.classList.remove('evaluation-lines-open');
                openStyle = getComputedStyle(engine.firstElementChild);
                result.push({label: 'collapsed analysis returns to one line', expected: 'nowrap', actual: openStyle.whiteSpace, passed: openStyle.whiteSpace === 'nowrap'});
                document.documentElement.classList.remove('chess-stage-tablet');
                actual = visibleLines();
                result.push({label: 'tablet off restores engine lines', expected: '3', actual: String(actual), passed: actual === 3});
                document.documentElement.classList.add('chess-stage-tablet');
                const panel = document.createElement('div');
                panel.className = 'game-sidebar-container';
                panel.style.setProperty('width', '600px', 'important');
                panel.innerHTML = '<div class=""board-tab-container-component"">Game tabs</div><div class=""game-sidebar-tab-component""><div class=""game-sidebar-tab-tabs"">Move tabs</div><div class=""game-sidebar-tab-moves-component""></div></div>';
                document.body.appendChild(panel);
                const video = document.createElement('div');
                video.className = 'game-sidebar-stream';
                video.innerHTML = '<div class=""stream-iframe""></div>';
                panel.prepend(video);
                const videoBox = video.getBoundingClientRect();
                const frameBox = video.firstElementChild.getBoundingClientRect();
                result.push({label: 'broadcast area is 16:9', expected: '16:9', actual: videoBox.width + 'x' + videoBox.height, passed: Math.abs(videoBox.width / videoBox.height - 16 / 9) < .02});
                result.push({label: 'broadcast fills its frame', expected: 'same size', actual: frameBox.width + 'x' + frameBox.height, passed: Math.abs(frameBox.width - (videoBox.width - 2)) < 2 && Math.abs(frameBox.height - (videoBox.height - 2)) < 2});
                const nav = [...panel.querySelectorAll('.board-tab-container-component, .game-sidebar-tab-tabs')];
                const navHidden = () => nav.every(node => getComputedStyle(node).display === 'none');
                result.push({label: 'tablet hides game navigation on moves', expected: 'hidden', actual: navHidden() ? 'hidden' : 'visible', passed: navHidden()});
                document.documentElement.classList.remove('chess-stage-tablet');
                result.push({label: 'normal view restores game navigation', expected: 'visible', actual: navHidden() ? 'hidden' : 'visible', passed: nav.every(node => getComputedStyle(node).display !== 'none')});
                document.documentElement.classList.add('chess-stage-tablet');
                const footer = document.createElement('div');
                footer.className = 'game-sidebar-footer-component';
                panel.appendChild(footer);
                result.push({label: 'footer has no extra line against the history', expected: '0px', actual: getComputedStyle(footer).borderTopWidth, passed: getComputedStyle(footer).borderTopWidth === '0px'});
                panel.querySelector('.game-sidebar-tab-moves-component').remove();
                result.push({label: 'other tabs retain navigation', expected: 'visible', actual: navHidden() ? 'hidden' : 'visible', passed: nav.every(node => getComputedStyle(node).display !== 'none')});
                if (matchMedia('(hover: hover)').matches) {
                    const stream = document.createElement('div');
                    stream.className = 'game-sidebar-stream';
                    stream.innerHTML = '<div id=""chess-stage-volume"" style=""transition:none""><button>Volume</button></div>';
                    document.body.appendChild(stream);
                    const control = stream.firstElementChild;
                    let opacity = getComputedStyle(control).opacity;
                    result.push({label: 'volume is hidden when inactive', expected: '0', actual: opacity, passed: opacity === '0'});
                    control.querySelector('button').focus();
                    opacity = getComputedStyle(control).opacity;
                    result.push({label: 'volume appears on keyboard focus', expected: '1', actual: opacity, passed: opacity === '1'});
                }
                select(1, 'white-move');
                const highlight = rows.querySelector('.node-highlight-content.selected');
                const highlightStyle = getComputedStyle(highlight);
                result.push({label: 'selected highlight surrounds the text', expected: 'at least text height', actual: String(highlight.getBoundingClientRect().height), passed: highlight.getBoundingClientRect().height >= parseFloat(highlightStyle.fontSize) * 1.1});
                const captured = document.createElement('div');
                captured.id = 'board-layout-player-top';
                captured.innerHTML = '<div class=""player-pieces"">captured</div>';
                document.body.appendChild(captured);
                const pieceTransform = getComputedStyle(captured.firstElementChild).transform;
                result.push({label: 'captured pieces are enlarged', expected: 'scaled', actual: pieceTransform, passed: pieceTransform !== 'none'});
                const holder = document.createElement('div');
                holder.style.width = '178px';
                holder.innerHTML = '<div class=""player-clock clock-black clock-top"" style=""display:flex;justify-content:center;position:relative""><div class=""clock-bar""></div><span class=""clock-value"" style=""white-space:nowrap"">1:26:08</span></div>';
                document.body.appendChild(holder);
                const clock = holder.querySelector('.player-clock');
                const value = holder.querySelector('.clock-value');
                const bar = getComputedStyle(holder.querySelector('.clock-bar'));
                result.push({label: 'clock bar stays inside rounded border', expected: 'inset', actual: bar.left + ' ' + bar.bottom, passed: parseFloat(bar.left) >= 4 && parseFloat(bar.bottom) >= 3});
                for (const time of ['1:26:08', '10:26:08']) {
                    value.textContent = time;
                    const range = document.createRange();
                    range.selectNodeContents(value);
                    const textWidth = range.getBoundingClientRect().width;
                    const width = clock.getBoundingClientRect().width;
                    result.push({label: 'clock fits ' + time, expected: '<= ' + width, actual: String(textWidth), passed: textWidth <= width - 4});
                }
                return JSON.stringify(result);
            })()";
            string encoded = await browser.CoreWebView2.ExecuteScriptAsync(script);
            string json = new JavaScriptSerializer().Deserialize<string>(encoded);
            var results = new JavaScriptSerializer().Deserialize<TestResult[]>(json);
            foreach (var result in results)
            {
                Console.WriteLine((result.passed ? "PASS " : "FAIL ") + result.label +
                    (result.passed ? "" : ": expected " + result.expected + ", got " + result.actual));
                if (!result.passed) failures++;
            }
        }
        catch (Exception error)
        {
            Console.WriteLine("FAIL tablet layout test: " + error);
            failures++;
        }
        finally { Close(); }
    }

    public sealed class TestResult
    {
        public string label { get; set; }
        public string expected { get; set; }
        public string actual { get; set; }
        public bool passed { get; set; }
    }
}
