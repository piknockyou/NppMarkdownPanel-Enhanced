using NppMarkdownPanel.Entities;
using NppMarkdownPanel.Generator;
using NppMarkdownPanel.Webbrowser;
using PanelCommon;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using TheArtOfDev.HtmlRenderer.WinForms.Utilities;
using Webview2Viewer;

namespace NppMarkdownPanel.Forms
{
    public partial class MarkdownPreviewForm : DockingFormBase, IViewerInterface
    {
        const string DEFAULT_HTML_BASE =
         @"<!DOCTYPE html>
            <html>
                <head>                    
                    <meta http-equiv=""X-UA-Compatible"" content=""IE=edge""></meta>
                    <meta http-equiv=""content-type"" content=""text/html; charset=utf-8""></meta>
                    <title>{0}</title>
                    <style id=""npp-reading-theme"" type=""text/css"">
                    {1}
                    </style>
STOCK_CSS_PLACEHOLDER
LIGHT_CSS_PLACEHOLDER
DARK_NEUTRAL_CSS_PLACEHOLDER
                    <script src=""https://cdn.jsdelivr.net/npm/mermaid@11/dist/mermaid.min.js"" onerror=""this.remove();""></script>
                    <script>
                    if(typeof mermaid!=='undefined'){{mermaid.initialize({{ startOnLoad: false }});}}
                    </script>
MATH_RENDERER_HEAD_PLACEHOLDER
WIDGET_SCRIPTS_PLACEHOLDER
                </head>
                <body class=""markdown-body"" style=""{2}"">
                {3}
                <script>
                if(typeof mermaid!=='undefined'){{mermaid.run();}}
                if(window.typesetMath){{window.typesetMath(document.body);}}
                </script>
READING_DEFAULTS_PLACEHOLDER
READING_PANEL_PLACEHOLDER
                </body>
            </html>
            ";

        const string OUTLINE_HTML_BASE =
         @"<!DOCTYPE html>
            <html>
                <head>                    
                    <meta http-equiv=""X-UA-Compatible"" content=""IE=edge""></meta>
                    <meta http-equiv=""content-type"" content=""text/html; charset=utf-8""></meta>
                    <title>{0}</title>
                    <style id=""npp-reading-theme"" type=""text/css"">
                    {1}
                    </style>
STOCK_CSS_PLACEHOLDER
LIGHT_CSS_PLACEHOLDER
DARK_NEUTRAL_CSS_PLACEHOLDER
                    <script src=""https://cdn.jsdelivr.net/npm/mermaid@11/dist/mermaid.min.js"" onerror=""this.remove();""></script>
                    <script>
                    if(typeof mermaid!=='undefined'){{mermaid.initialize({{ startOnLoad: false }});}}
                    </script>
MATH_RENDERER_HEAD_PLACEHOLDER
WIDGET_SCRIPTS_PLACEHOLDER
                </head>
                <body class=""outline-enabled"" style=""{2}"">
                    <nav id=""outline-sidebar"" class=""outline-sidebar"">
                        <div class=""outline-header"">Outline</div>
                        <div id=""outline-content"" class=""outline-content""></div>
                    </nav>
                    <div id=""outline-main"" class=""outline-main markdown-body"">{3}</div>
                    <button id=""outline-toggle"" class=""outline-toggle"" title=""Toggle Outline"" onclick=""document.getElementById('outline-sidebar').classList.toggle('collapsed');this.classList.toggle('collapsed');"">&#9776;</button>
OUTLINE_SCRIPT_PLACEHOLDER
READING_DEFAULTS_PLACEHOLDER
READING_PANEL_PLACEHOLDER
                    <script>
                    if(typeof mermaid!=='undefined'){{mermaid.run();}}
                    if(window.typesetMath){{window.typesetMath(document.getElementById('outline-main'));}}
                    </script>
                </body>
            </html>
            ";

        const string MATHJAX_HEAD_LOCAL = @"
                    <script>
                    window.MathJax = {
                        loader: { paths: { fonts: 'http://markdownpanel-assets/mathjax-fonts' } },
                        output: { font: 'mathjax-stix2' },
                        tex: {
                            inlineMath: [['\\(','\\)'], ['$','$']],
                            displayMath: [['\\[','\\]'], ['$$','$$']],
                            processEscapes: true
                        },
                        startup: { typeset: true }
                    };
                    </script>
                    <script src=""http://markdownpanel-assets/mathjax/tex-chtml.js""></script>
                    <script>
                    window.typesetMath = function(root) {
                        if (!root) return Promise.resolve();
                        var tries = 0;
                        return new Promise(function(resolve) {
                            (function wait() {
                                if (window.MathJax && MathJax.startup && MathJax.typesetPromise) {
                                    MathJax.startup.promise
                                        .then(function() { return MathJax.typesetPromise([root]); })
                                        .then(function() { resolve(); })
                                        .catch(function(error) { console.error('MathJax typesetting failed:', error); resolve(); });
                                    return;
                                }
                                if (++tries > 100) { resolve(); return; }
                                setTimeout(wait, 100);
                            })();
                        });
                    };
                    window.clearTypesetMath = function(root) {
                        if (root && window.MathJax && MathJax.typesetClear) MathJax.typesetClear([root]);
                    };
                    setTimeout(function() {
                        if (window.MathJax && MathJax.startup && MathJax.typesetPromise) return;
                        if (window.MathJax && MathJax.loader && MathJax.loader.paths) MathJax.loader.paths.fonts = 'https://cdn.jsdelivr.net/npm/@mathjax';
                        var s = document.createElement('script');
                        s.src = 'https://cdn.jsdelivr.net/npm/mathjax@4/tex-chtml.js';
                        s.onload = function() { if (window.typesetMath) window.typesetMath(document.body); };
                        document.head.appendChild(s);
                    }, 3000);
                    </script>";

        const string MATHJAX_HEAD_CDN = @"
                    <script>
                    window.MathJax = {
                        output: { font: 'mathjax-stix2' },
                        tex: {
                            inlineMath: [['\\(','\\)'], ['$','$']],
                            displayMath: [['\\[','\\]'], ['$$','$$']],
                            processEscapes: true
                        },
                        startup: { typeset: true }
                    };
                    </script>
                    <script src=""https://cdn.jsdelivr.net/npm/mathjax@4/tex-chtml.js"" onerror=""this.remove();""></script>
                    <script>
                    window.typesetMath = function(root) {
                        if (!root) return Promise.resolve();
                        var tries = 0;
                        return new Promise(function(resolve) {
                            (function wait() {
                                if (window.MathJax && MathJax.startup && MathJax.typesetPromise) {
                                    MathJax.startup.promise
                                        .then(function() { return MathJax.typesetPromise([root]); })
                                        .then(function() { resolve(); })
                                        .catch(function(error) { console.error('MathJax typesetting failed:', error); resolve(); });
                                    return;
                                }
                                if (++tries > 100) { resolve(); return; }
                                setTimeout(wait, 100);
                            })();
                        });
                    };
                    window.clearTypesetMath = function(root) {
                        if (root && window.MathJax && MathJax.typesetClear) MathJax.typesetClear([root]);
                    };
                    </script>";

        // Full-HTML widgets: scripts embedded in the document must run like in a
        // standalone browser. The first paint parses them natively; every later
        // incremental update replaces innerHTML (which never runs scripts), so
        // the update path calls window.reviveWidgetScripts(root) to re-create
        // each script element in place and in order.
        const string WIDGET_SCRIPTS_HEAD = @"
                    <script>
                    window.reviveWidgetScripts = function(root) {
                        if (!root || !root.querySelectorAll) return;
                        var scripts = root.querySelectorAll('script');
                        for (var i = 0; i < scripts.length; i++) {
                            (function(old) {
                                if (old.getAttribute('data-revived') === '1') return;
                                var s = document.createElement('script');
                                for (var a = 0; a < old.attributes.length; a++) {
                                    var at = old.attributes[a];
                                    if (at.name === 'data-revived') continue;
                                    try { s.setAttribute(at.name, at.value); } catch (e) {}
                                }
                                s.setAttribute('data-revived', '1');
                                old.setAttribute('data-revived', '1');
                                s.text = old.textContent || '';
                                old.parentNode.replaceChild(s, old);
                            })(scripts[i]);
                        }
                    };
                    </script>";

        const string OUTLINE_SCRIPT = @"<script>
(function(){
    var content = document.getElementById('outline-content');
    var main = document.getElementById('outline-main');
    var sidebar = document.getElementById('outline-sidebar');
    var toggle = document.getElementById('outline-toggle');

    window.buildOutline = function() {
        content.innerHTML = '';
        var hs = main.querySelectorAll('h1, h2, h3, h4, h5, h6');
        if (hs.length === 0) {
            sidebar.style.display = 'none';
            toggle.style.display = 'none';
            return;
        }
        sidebar.style.display = '';
        toggle.style.display = '';
        var min = 7;
        for (var i = 0; i < hs.length; i++) {
            var lvl = parseInt(hs[i].tagName.substring(1));
            if (lvl < min) min = lvl;
        }
        for (var i = 0; i < hs.length; i++) {
            var h = hs[i];
            var lvl = parseInt(h.tagName.substring(1)) - min + 1;
            var txt = h.textContent || h.innerText || '';
            var ln = h.getAttribute('data-line') || '';
            var a = document.createElement('a');
            a.className = 'outline-item outline-l' + lvl;
            a.setAttribute('data-line', ln);
            a.textContent = txt;
            a.addEventListener('click', function(e) {
                e.preventDefault();
                var t = main.querySelector('[data-line=""' + this.getAttribute('data-line') + '""]');
                if (t) t.scrollIntoView({behavior:'smooth',block:'start'});
            });
            content.appendChild(a);
        }
    };

    window.addEventListener('scroll', function() {
        var items = content.querySelectorAll('.outline-item');
        if (items.length === 0) return;
        var hs = main.querySelectorAll('h1, h2, h3, h4, h5, h6');
        var sp = window.scrollY + 140;
        var fl = null;
        for (var i = 0; i < hs.length; i++) {
            if (hs[i].getBoundingClientRect().top + window.scrollY <= sp) fl = hs[i].getAttribute('data-line');
        }
        for (var i = 0; i < items.length; i++) items[i].classList.remove('active');
        if (fl) {
            var m = content.querySelector('[data-line=""' + fl + '""]');
            if (m) m.classList.add('active');
        }
    });

    buildOutline();
})();
</script>";

        const string MSG_NO_SUPPORTED_FILE_EXT = "<h3>The current file <u>{0}</u> has no valid Markdown file extension.</h3><div>Valid file extensions:{1}</div>";

        private Task<RenderResult> renderTask;
        private int renderGeneration;

        private string htmlContentForExport;
        private string currentMarkdownText;
        private Settings settings;
        private string currentFilePath;
        private IWebbrowserControl webbrowserControl;
        private IWebbrowserControl webview1Instance;
        private IWebbrowserControl webview2Instance;
        private bool cleanupStarted;
        private Action<int> checkboxToggleHandler;
        private Action<int> radioToggleHandler;

        public void SetCheckboxToggleHandler(Action<int> handler)
        {
            checkboxToggleHandler = handler;
            if (webbrowserControl != null)
            {
                webbrowserControl.CheckboxToggleAction = handler;
            }
        }

        public void SetRadioToggleHandler(Action<int> handler)
        {
            radioToggleHandler = handler;
            if (webbrowserControl != null)
            {
                webbrowserControl.RadioToggleAction = handler;
            }
        }

        public void UpdateSettings(Settings newSettings, Action<string> openLocalFileInNppAction)
        {
            this.settings = newSettings;

            var isDarkModeEnabled = newSettings.IsDarkModeEnabled;
            if (isDarkModeEnabled)
            {
                tbPreview.BackColor = Color.Black;

                foreach (ToolStripItem tsItem in tbPreview.Items)
                {
                    tsItem.ForeColor = Color.White;
                }

                // Footer
                toolStripStatusLabel1.ForeColor = Color.White;
                footerStatusStrip.BackColor = Color.Black;
            }
            else
            {
                tbPreview.BackColor = SystemColors.Control;

                foreach (ToolStripItem tsItem in tbPreview.Items)
                {
                    tsItem.ForeColor = SystemColors.ControlText;
                }

                // Footer
                footerStatusStrip.BackColor = SystemColors.Control;
                toolStripStatusLabel1.ForeColor = SystemColors.ControlText;
            }

            tbPreview.Visible = newSettings.ShowToolbar;
            footerStatusStrip.Visible = newSettings.ShowStatusbar;

            if (webbrowserControl != null && webbrowserControl.GetRenderingEngineName() != settings.RenderingEngine)
            {
                InitRenderingEngine(settings, openLocalFileInNppAction);
            }

        }

        private MarkdownService markdownService;
        private ActionRef<Message> wndProcCallback;

        public static IViewerInterface InitViewer(Settings settings, ActionRef<Message> wndProcCallback)
        {
            return new MarkdownPreviewForm(settings, wndProcCallback);
        }

        private MarkdownPreviewForm(Settings settings, ActionRef<Message> wndProcCallback)
        {
            InitializeComponent();

            this.wndProcCallback = wndProcCallback;
            markdownService = new MarkdownService(new MarkdigWrapper.MarkdigWrapper());
            markdownService.PreProcessorCommandFilename = settings.PreProcessorCommandFilename;
            markdownService.PreProcessorArguments = settings.PreProcessorArguments;
            markdownService.PostProcessorCommandFilename = settings.PostProcessorCommandFilename;
            markdownService.PostProcessorArguments = settings.PostProcessorArguments;
            this.settings = settings;
            panel1.Visible = true;

            //InitRenderingEngine(settings);
        }

        public void InitRenderingEngine(Settings newSettings, Action<string> openLocalFileInNppAction)
        {
            panel1.Controls.Clear();

            if (newSettings.IsRenderingEngineIE11())
            {
                if (webview1Instance == null)
                {
                    webbrowserControl = new IE11WebbrowserControl();
                    webbrowserControl.Initialize(newSettings.ZoomLevel, openLocalFileInNppAction);
                    webview1Instance = webbrowserControl;
                }
                else
                {
                    webbrowserControl = webview1Instance;
                }
            }
            else if (newSettings.IsRenderingEngineEdge())
            {
                if (webview2Instance == null)
                {
                    webbrowserControl = new Webview2WebbrowserControl();
                    webbrowserControl.Initialize(newSettings.ZoomLevel, openLocalFileInNppAction);
                    webview2Instance = webbrowserControl;
                }
                else
                {
                    webbrowserControl = webview2Instance;
                }
            }

            webbrowserControl.AddToHost(panel1);
            webbrowserControl.RenderingDoneAction = () => { HideScreenshotAndShowBrowser(); };
            webbrowserControl.StatusTextChangedAction = (status) => { toolStripStatusLabel1.Text = status; };
            webbrowserControl.CheckboxToggleAction = checkboxToggleHandler;
            webbrowserControl.RadioToggleAction = radioToggleHandler;
            webbrowserControl.PanelActionRequested = (action) =>
            {
                // One document, three destinations: the same export HTML
                // is written, copied or printed.
                if (action == "save-html") ShowSaveAs();
                else if (action == "copy-markdown") CopyMarkdownToClipboard();
                else if (action == "copy-html") CopyExportToClipboard();
                else if (action == "export-pdf") ExportToPdf();
            };
            webbrowserControl.ReadingSettingsChangedAction = (key, value) =>
            {
                if (key == "zoom" && double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var zoom))
                    settings.ReadingZoom = Math.Max(0.6, Math.Min(2.0, zoom));
                else if (key == "width" && int.TryParse(value, out var width))
                    settings.ReadingWidth = Math.Max(320, Math.Min(2400, width));
                else if (key == "theme" && (value == "vercel" || value == "dark" || value == "light" || value == "default"))
                    settings.ReadingTheme = value;
                else if (key == "exportToc")
                    settings.ReadingExportToc = value != "false";
                else if (key == "exportSettings")
                    settings.ReadingExportSettings = value != "false";
                else return;
                if (readingSettingsSaver != null)
                    readingSettingsSaver(key, value);
            };
        }

        private RenderResult RenderHtmlInternal(string currentText, string filepath)
        {
            var defaultBodyStyle = "";
            var markdownStyleContent = GetCssContent();
            var htmlTemplate = settings.ShowOutline ? OUTLINE_HTML_BASE : DEFAULT_HTML_BASE;

            if (!IsValidFileExtension(currentFilePath))
            {
                var invalidExtensionMessageBody = string.Format(MSG_NO_SUPPORTED_FILE_EXT, Path.GetFileName(filepath), settings.SupportedFileExt);
                var invalidExtensionMessage = InjectMathRenderer(string.Format(htmlTemplate, Path.GetFileName(filepath), markdownStyleContent, defaultBodyStyle, invalidExtensionMessageBody), false);
                invalidExtensionMessage = InjectReadingDefaults(invalidExtensionMessage);
                invalidExtensionMessage = InjectReadingPanel(invalidExtensionMessage);
                invalidExtensionMessage = InjectStockCss(invalidExtensionMessage);
                invalidExtensionMessage = InjectLightCss(invalidExtensionMessage);
                                invalidExtensionMessage = InjectDarkNeutralCss(invalidExtensionMessage);
                if (settings.ShowOutline)
                    invalidExtensionMessage = InjectOutlineScript(invalidExtensionMessage);

                return new RenderResult(invalidExtensionMessage, invalidExtensionMessage, invalidExtensionMessageBody, markdownStyleContent);
            }

            var resultForBrowser = markdownService.ConvertToHtml(currentText, filepath, true);
            var resultForExport = markdownService.ConvertToHtml(currentText, null, false);

            // A saved reader without the settings menu has no switcher, so its
            // base stylesheet is the theme the owner chose, not the plugin's
            // dark-mode default.
            var exportStyleContent = settings.ReadingExportSettings ? markdownStyleContent : GetExportCssContent();
            exportStyleContent = PruneExportCss(resultForExport, exportStyleContent);

            var markdownHtmlBrowser = InjectMathRenderer(string.Format(htmlTemplate, Path.GetFileName(filepath), markdownStyleContent, defaultBodyStyle, resultForBrowser), false);
            var markdownHtmlFileExport = InjectMathRenderer(string.Format(htmlTemplate, Path.GetFileName(filepath), exportStyleContent, defaultBodyStyle, resultForExport), true);
            markdownHtmlFileExport = StripUnusedMermaid(markdownHtmlFileExport, resultForExport);
            markdownHtmlFileExport = StripUnusedMath(markdownHtmlFileExport, resultForExport);

            // The native outline sidebar is preview chrome: exports carry
            // neither its script nor its markup (see RemoveNativeOutline).
            if (settings.ShowOutline)
            {
                markdownHtmlBrowser = InjectOutlineScript(markdownHtmlBrowser);
            }
            markdownHtmlBrowser = InjectReadingDefaults(markdownHtmlBrowser);
            markdownHtmlBrowser = InjectReadingPanel(markdownHtmlBrowser);
            // The export is a standalone reader: reading panel with its
            // outline, the theme styles its switches ask for, and the
            // author's current theme as the starting point. The native
            // outline belongs to the host and never travels. Each half is
            // carried only when its export setting asks for it, and a
            // placeholder that carries nothing is removed, never printed.
            if (settings.ReadingExportToc || settings.ReadingExportSettings)
            {
                markdownHtmlFileExport = InjectReadingDefaults(markdownHtmlFileExport);
                markdownHtmlFileExport = InjectReadingPanel(markdownHtmlFileExport, true, settings.ReadingExportToc, settings.ReadingExportSettings);
            }
            else
            {
                markdownHtmlFileExport = ClearReadingPlaceholders(markdownHtmlFileExport);
            }
            markdownHtmlFileExport = RemoveNativeOutline(markdownHtmlFileExport);
            markdownHtmlFileExport = RemoveExportLineMetadata(markdownHtmlFileExport);
            markdownHtmlBrowser = InjectStockCss(markdownHtmlBrowser);
            markdownHtmlBrowser = InjectLightCss(markdownHtmlBrowser);
                        markdownHtmlBrowser = InjectDarkNeutralCss(markdownHtmlBrowser);
            if (settings.ReadingExportSettings)
            {
                markdownHtmlFileExport = InjectStockCss(markdownHtmlFileExport);
                markdownHtmlFileExport = InjectLightCss(markdownHtmlFileExport);
                markdownHtmlFileExport = InjectDarkNeutralCss(markdownHtmlFileExport);
            }
            else
            {
                // No switcher travels, so pin the owner's theme: exactly the
                // one block the panel would enable for it, the rest empty.
                markdownHtmlFileExport = InjectPinnedExportTheme(markdownHtmlFileExport);
            }

            return new RenderResult(markdownHtmlBrowser, markdownHtmlFileExport, resultForBrowser, markdownStyleContent);
        }

        private string GetCssContent()
        {
            // Path of plugin directory
            var cssContent = "";

            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);

            var defaultCss = settings.IsDarkModeEnabled ? Settings.DefaultDarkModeCssFile : Settings.DefaultCssFile;
            var customCssFile = settings.IsDarkModeEnabled ? settings.CssDarkModeFileName : settings.CssFileName;
            if (File.Exists(customCssFile))
            {
                cssContent = File.ReadAllText(customCssFile);
            }
            else
            {
                cssContent = File.ReadAllText(assemblyPath + "\\" + defaultCss);
            }

            return cssContent;
        }

        private string GetExportCssContent()
        {
            // A saved reader without the settings menu cannot switch themes,
            // so pin the theme the owner chose. A missing companion falls back
            // to the normal preview stylesheet, never to an unstyled page.
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);
            string fileName;
            switch (settings.ReadingTheme)
            {
                case "light": fileName = "style-light.css"; break;
                case "dark": fileName = "style-dark-neutral.css"; break;
                case "default": fileName = "style-upstream.css"; break;
                default: fileName = settings.IsDarkModeEnabled ? Settings.DefaultDarkModeCssFile : Settings.DefaultCssFile; break;
            }
            var path = Path.Combine(assemblyPath, fileName);
            if (!File.Exists(path))
                path = Path.Combine(assemblyPath, settings.IsDarkModeEnabled ? Settings.DefaultDarkModeCssFile : Settings.DefaultCssFile);
            return File.ReadAllText(path);
        }

        private string GetFreshExportHtml()
        {
            // The reading panel carries two export checkboxes, and they can
            // change between renders. Rebuild on demand so the saved or copied
            // file always follows the current settings and text.
            if (!string.IsNullOrEmpty(currentMarkdownText) && !string.IsNullOrEmpty(currentFilePath))
                htmlContentForExport = RenderHtmlInternal(currentMarkdownText, currentFilePath).ResultForExport;
            return htmlContentForExport;
        }

        public void RenderMarkdown(string currentText, string filepath, bool preserveVerticalScrollPosition = true)
        {
            if (webbrowserControl == null) return;

            Action renderAction = () =>
            {
                int myGeneration = ++renderGeneration;
                MakeAndDisplayScreenShot();
                webbrowserControl.PrepareContentUpdate(preserveVerticalScrollPosition);

                var context = TaskScheduler.FromCurrentSynchronizationContext();
                renderTask = new Task<RenderResult>(() => RenderHtmlInternal(currentText, filepath));
                renderTask.ContinueWith((renderedText) =>
                {
                    if (!cleanupStarted && myGeneration == renderGeneration)
                    {
                        webbrowserControl.SetContent(renderedText.Result.ResultForBrowser, renderedText.Result.ResultBody, renderedText.Result.ResultStyle, currentFilePath);
                        htmlContentForExport = renderedText.Result.ResultForExport;
                        currentMarkdownText = currentText;
                        if (!String.IsNullOrWhiteSpace(settings.HtmlFileName))
                        {
                            bool valid = Utils.ValidateFileSelection(settings.HtmlFileName, out string fullPath, out string error, "HTML Output");
                            if (valid)
                            {
                                settings.HtmlFileName = fullPath;
                                writeHtmlContentToFile(settings.HtmlFileName);
                            }
                        }
                        webbrowserControl.SetZoomLevel(settings.ZoomLevel);
                    }

                }, context);
                renderTask.Start();
            };
            webbrowserControl.AfterInitCompletedAction = renderAction;
            if (webbrowserControl.IsInitialized())
            {
                webbrowserControl.AfterInitCompletedAction = null;
                renderAction();
            }
        }

        /// <summary>
        /// Makes and displays a screenshot of the current browser content to prevent it from flickering 
        /// while loading updated content
        /// </summary>
        private void MakeAndDisplayScreenShot()
        {
            if (webbrowserControl == null) return;

            Bitmap bm = webbrowserControl.MakeScreenshot();
            if (bm != null)
            {
                pictureBoxScreenshot.Image = bm;
                pictureBoxScreenshot.Visible = true;
            }

        }

        private void HideScreenshotAndShowBrowser()
        {
            if (webbrowserControl == null) return;

            if (pictureBoxScreenshot.Image != null)
            {
                pictureBoxScreenshot.Visible = false;
                pictureBoxScreenshot.Image = null;
            }
        }

        public void ScrollToElementWithLineNo(int lineNo)
        {
            if (webbrowserControl == null) return;

            webbrowserControl.ScrollToElementWithLineNo((int)lineNo);
        }

        protected override void WndProc(ref Message m)
        {
            wndProcCallback(ref m);

            //Continue the processing, as we only toggle
            base.WndProc(ref m);
        }

        private void btnSaveHtml_Click(object sender, EventArgs e)
        {
            ShowSaveAs();
        }

        private void ShowSaveAs()
        {
            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "html files (*.html, *.htm)|*.html;*.htm|All files (*.*)|*.*";
                saveFileDialog.RestoreDirectory = true;
                saveFileDialog.InitialDirectory = Path.GetDirectoryName(currentFilePath);
                saveFileDialog.FileName = Path.GetFileNameWithoutExtension(currentFilePath);
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    writeHtmlContentToFile(saveFileDialog.FileName);
                    PostPanelResult("save-html", true, "Saved to " + saveFileDialog.FileName);
                }
                else
                {
                    PostPanelResult("save-html", false, "Save cancelled.");
                }
            }
        }

        private void writeHtmlContentToFile(string filename)
        {
            if (!string.IsNullOrEmpty(filename))
            {
                File.WriteAllText(filename, GetFreshExportHtml());
            }
        }

        private void CopyMarkdownToClipboard()
        {
            // The source text, exactly as the editor holds it. The plain
            // Clipboard.SetText call failed on the live build (the button
            // stayed busy and the clipboard never changed), so both copy
            // actions share the data-object path the HTML copy proves.
            try
            {
                var text = currentMarkdownText ?? "";
                if (text.Length == 0)
                    throw new InvalidOperationException("The document text is not ready yet.");
                var data = new DataObject();
                data.SetData(DataFormats.Text, text);
                data.SetData(DataFormats.UnicodeText, text);
                SetClipboardDataWithRetry(data);
                PostPanelResult("copy-markdown", true, "Copied");
            }
            catch (Exception error)
            {
                LogPanelFailure("copy-markdown", error);
                PostPanelResult("copy-markdown", false, "Could not copy: " + error.Message);
            }
        }

        private static void SetClipboardDataWithRetry(DataObject data)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(data, true);
                    return;
                }
                catch (Exception)
                {
                    if (attempt >= 4) throw;
                    System.Threading.Thread.Sleep(120);
                }
            }
        }

        private void CopyExportToClipboard()
        {
            // Exactly what Save writes: the same document reaches the
            // clipboard as CF_HTML. Its text flavour is the HTML source
            // itself, so a plain-text paste is the saved file, not the
            // Markdown that produced it.
            try
            {
                var html = GetFreshExportHtml();
                var data = ClipboardHelper.CreateDataObject(html, html);
                SetClipboardDataWithRetry(data);
                PostPanelResult("copy-html", true, "Copied");
            }
            catch (Exception error)
            {
                LogPanelFailure("copy-html", error);
                PostPanelResult("copy-html", false, "Could not copy: " + error.Message);
            }
        }

        private static void LogPanelFailure(string action, Exception error)
        {
            // A failed copy leaves no trace on screen; the temp log is the
            // only place the reason survives for the next look.
            try
            {
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NppMarkdownPanel-actions.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + action + ": " + error.GetType().Name + ": " + error.Message + Environment.NewLine);
            }
            catch (Exception)
            {
            }
        }

        private void PostPanelResult(string action, bool ok, string message)
        {
            if (webbrowserControl == null) return;
            var safe = (message ?? "").Replace(";", ",");
            webbrowserControl.PostMessageToPage("markdownPanelResult;" + (ok ? "1" : "0") + ";" + action + ";" + safe);
        }

        public bool IsValidFileExtension(string filename)
        {
            if (settings.AllowAllExtensions) return true;
            var currentExtension = Path.GetExtension(filename).ToLower();
            var matchExtensionList = false;
            try
            {
                matchExtensionList = settings.SupportedFileExt.Split(',').Any(ext => ext != null && currentExtension.Equals("." + ext.Trim().ToLower()));
                if (currentExtension == "" && settings.SupportFilesWithNoExt) matchExtensionList = true;
            }
            catch (Exception)
            {
            }

            return matchExtensionList;
        }

        public void SetMarkdownFilePath(string filepath, bool isRename = false)
        {
            if (webbrowserControl == null) return;

            if (isRename)
            {
                webbrowserControl.CurrentDocumentRenamed(filepath);
            }
            else
            {
                if (currentFilePath != filepath)
                {
                    // We're about to switch to a new file. Stop tracking the current scolly value, as we can get unexpected results now...
                    webbrowserControl.StopScrollPositionTracking();
                }
            }

            currentFilePath = filepath;

        }

        public void Cleanup()
        {
            cleanupStarted = true;
            if (renderTask != null)
            {
                renderTask.Wait();
                renderTask = null;
            }
            if (webview2Instance != null)
            {
                webview2Instance.Dispose();
                webview2Instance = null;
            }
        }

        private static string InjectOutlineScript(string html)
        {
            return html.Replace("OUTLINE_SCRIPT_PLACEHOLDER", OUTLINE_SCRIPT);
        }

        private string GetReadingPanelScript(bool forExport = false, bool includeToc = true, bool includeSettings = true)
        {
            // Zoom and width controls share the VS Code reading contract: the
            // theme consumes --vsc-reading-* variables, this script sets them.
            // The file ships with the theme (the installer copies it next to
            // the CSS); a missing file leaves the preview without controls,
            // never broken. A saved reader has no host, so it uses the
            // variant with the live-only export actions stripped, and only
            // the variant that matches the two export switches. A missing
            // variant falls back toward the full panel, never to no panel.
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);
            var panelPath = assemblyPath + "\\reading-panel.js";
            if (forExport)
            {
                var readerPath = assemblyPath + "\\reading-panel-reader.js";
                var tocOnlyPath = assemblyPath + "\\reading-panel-reader-toconly.js";
                var settingsOnlyPath = assemblyPath + "\\reading-panel-reader-settingsonly.js";
                if (includeToc && includeSettings)
                {
                    if (File.Exists(readerPath))
                        panelPath = readerPath;
                }
                else if (includeToc && File.Exists(tocOnlyPath))
                    panelPath = tocOnlyPath;
                else if (includeSettings && File.Exists(settingsOnlyPath))
                    panelPath = settingsOnlyPath;
                else if (File.Exists(readerPath))
                    panelPath = readerPath;
            }
            if (!File.Exists(panelPath))
                return "";
            return "<script>" + File.ReadAllText(panelPath) + "</script>";
        }

        private string InjectReadingPanel(string html, bool forExport = false, bool includeToc = true, bool includeSettings = true)
        {
            return html.Replace("READING_PANEL_PLACEHOLDER", GetReadingPanelScript(forExport, includeToc, includeSettings));
        }

        private static string ClearReadingPlaceholders(string html)
        {
            // Both export switches are off: no panel and no defaults travel,
            // so their markers must vanish instead of printing as text.
            return html.Replace("READING_DEFAULTS_PLACEHOLDER", "").Replace("READING_PANEL_PLACEHOLDER", "");
        }

        private string InjectPinnedExportTheme(string html)
        {
            // Mirrors the panel switcher: vercel lives in the always-present
            // npp-reading-theme block, the other three names each own one
            // placeholder block. Anything unknown pins nothing but vercel.
            var theme = (settings.ReadingTheme ?? "").ToLowerInvariant();
            html = html.Replace("STOCK_CSS_PLACEHOLDER", theme == "default" ? GetStockCss() : "");
            html = html.Replace("LIGHT_CSS_PLACEHOLDER", theme == "light" ? GetLightCss() : "");
            html = html.Replace("DARK_NEUTRAL_CSS_PLACEHOLDER", theme == "dark" ? GetDarkNeutralCss() : "");
            return html;
        }

        private string GetReadingDefaultsScript()
        {
            // Durable reading settings (zoom/width/theme) from the plugin ini:
            // the panel prefers them over its local cache so they survive
            // sessions and document switches even where the WebView2 storage
            // does not. The theme allow-list keeps the inline script safe.
            var theme = settings.ReadingTheme;
            if (theme != "vercel" && theme != "dark" && theme != "light" && theme != "default")
                theme = "vercel";
            var zoom = settings.ReadingZoom.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return "<script>window.nppReadingDefaults={\"zoom\":" + zoom + ",\"width\":" + settings.ReadingWidth + ",\"theme\":\"" + theme + "\",\"exportToc\":" + (settings.ReadingExportToc ? "true" : "false") + ",\"exportSettings\":" + (settings.ReadingExportSettings ? "true" : "false") + "};</script>";
        }

        private string InjectReadingDefaults(string html)
        {
            return html.Replace("READING_DEFAULTS_PLACEHOLDER", GetReadingDefaultsScript());
        }

        private string RemoveNativeOutline(string html)
        {
            // The native outline sidebar and its toggle are preview chrome:
            // they never travel into saved or copied HTML. Each removal is
            // a no-op when its piece is absent (other template, switch off).
            var sidebar = html.IndexOf("<nav id=\"outline-sidebar\"");
            if (sidebar >= 0)
            {
                var sidebarEnd = html.IndexOf("</nav>", sidebar);
                if (sidebarEnd >= 0)
                    html = html.Remove(sidebar, sidebarEnd - sidebar + "</nav>".Length);
            }
            var toggle = html.IndexOf("<button id=\"outline-toggle\"");
            if (toggle >= 0)
            {
                var toggleEnd = html.IndexOf("</button>", toggle);
                if (toggleEnd >= 0)
                    html = html.Remove(toggle, toggleEnd - toggle + "</button>".Length);
            }
            return html;
        }

        private static string PruneExportCss(string bodyHtml, string css)
        {
            // A saved reader uses .markdown-body, never .markdown-preview:
            // keep only the body parts of shared selector lists. The native
            // outline is preview chrome (see RemoveNativeOutline). Tables,
            // quotes and admonitions travel only when the body uses them.
            // The print block stays whole for paper.
            if (string.IsNullOrEmpty(css)) return css;
            var body = bodyHtml ?? "";
            var hasTable = body.IndexOf("<table", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var hasQuote = body.IndexOf("<blockquote", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var hasAdmonition = body.IndexOf("admonition", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var hasToken = body.IndexOf("class=\"token", System.StringComparison.OrdinalIgnoreCase) >= 0
                || body.IndexOf("class='token", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var printIndex = css.IndexOf("@media print", System.StringComparison.OrdinalIgnoreCase);
            string head = printIndex >= 0 ? css.Substring(0, printIndex) : css;
            string printBlock = printIndex >= 0 ? css.Substring(printIndex) : "";
            // Comments would glue to the next selector and trip the word
            // filters below (English words like "the" contain " th").
            head = System.Text.RegularExpressions.Regex.Replace(head, @"/\*.*?\*/", "", System.Text.RegularExpressions.RegexOptions.Singleline);
            var kept = new System.Text.StringBuilder();
            foreach (var chunk in head.Split('}'))
            {
                var brace = chunk.IndexOf('{');
                if (brace < 0) continue;
                var selector = chunk.Substring(0, brace).Trim();
                var declarations = chunk.Substring(brace + 1);
                if (selector.Length == 0) continue;
                if (selector.StartsWith("@")) { kept.Append(chunk).Append('}'); continue; }
                var parts = selector.Split(',');
                var live = new System.Collections.Generic.List<string>();
                foreach (var raw in parts)
                {
                    var part = raw.Trim();
                    if (part.Length == 0) continue;
                    if (part.IndexOf(".markdown-preview", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (part.IndexOf(".outline-", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (!hasTable && (part.IndexOf("table", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || part.IndexOf(" th", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || part.IndexOf(" td", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || part.IndexOf("th,", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || part.IndexOf("td,", System.StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    if (!hasQuote && part.IndexOf("blockquote", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (!hasAdmonition && part.IndexOf("admonition", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (!hasToken && part.IndexOf(".token", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    live.Add(part);
                }
                if (live.Count == 0) continue;
                kept.Append(string.Join(", ", live)).Append('{').Append(declarations).Append('}');
            }
            return kept.ToString() + printBlock;
        }

        private static string StripUnusedMermaid(string html, string bodyHtml)
        {
            // The template always carries the Mermaid runtime. A reader
            // without diagrams has no code fence that needs it.
            var body = bodyHtml ?? "";
            if (body.IndexOf("language-mermaid", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("class=\"mermaid", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("class='mermaid", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("```mermaid", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            html = System.Text.RegularExpressions.Regex.Replace(html, "<script[^>]*mermaid[^>]*></script>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"<script[^>]*>\s*if\(typeof mermaid[^<]*</script>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            return html;
        }

        private static string StripUnusedMath(string html, string bodyHtml)
        {
            // MathJax typesets Markdig mathematics, which the renderer marks
            // with class="math" (code spans never carry it, so prices like
            // $100 cannot keep the runtime alive). The end-of-body guarded
            // call stays: it is tiny and cannot run without MathJax.
            var body = bodyHtml ?? "";
            if (body.IndexOf("class=\"math", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("class='math", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("mjx-container", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            if (body.IndexOf("katex", System.StringComparison.OrdinalIgnoreCase) >= 0) return html;
            html = System.Text.RegularExpressions.Regex.Replace(html, @"<script>\s*window\.MathJax\s*=.*?</script>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"<script[^>]*src=""[^""]*mathjax[^""]*""[^>]*>\s*</script>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"<script>\s*window\.typesetMath\s*=.*?</script>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            return html;
        }

        private static string RemoveExportLineMetadata(string html)
        {
            // data-line is the live preview's scroll-sync anchor. A saved
            // reader has no editor, so the attribute is dead weight.
            return System.Text.RegularExpressions.Regex.Replace(html, " data-line=\"\\d+\"", "");
        }

        private Action<string, string> readingSettingsSaver;

        public void SetReadingSettingsSaver(Action<string, string> saver)
        {
            readingSettingsSaver = saver;
        }

        private string GetStockCss()
        {
            // Upstream stylesheet preserved by the installer as
            // style-upstream.css; feeds the theme switch in the reading
            // panel. A missing file hides the switch, never breaks the page.
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);
            var stockPath = assemblyPath + "\\style-upstream.css";
            if (!File.Exists(stockPath))
                return "";
            return "<style id=\"npp-reading-stock\" type=\"text/css\">" + File.ReadAllText(stockPath) + "</style>";
        }

        private string InjectStockCss(string html)
        {
            return html.Replace("STOCK_CSS_PLACEHOLDER", GetStockCss());
        }

        private string GetLightCss()
        {
            // Generated light companion to the custom theme
            // (see assets/theme/emit_light.py); installed beside
            // style.css by the installer. A missing file hides the
            // light option, never breaks the page.
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);
            var lightPath = assemblyPath + "\\style-light.css";
            if (!File.Exists(lightPath))
                return "";
            return "<style id=\"npp-reading-light\" type=\"text/css\">" + File.ReadAllText(lightPath) + "</style>";
        }

        private string InjectLightCss(string html)
        {
            return html.Replace("LIGHT_CSS_PLACEHOLDER", GetLightCss());
        }

        private string GetDarkNeutralCss()
        {
            // Generated neutral-dark companion to the custom theme
            // (see assets/theme/emit_dark.py); installed beside
            // style.css by the installer. A missing file hides the
            // dark option, never breaks the page.
            var assemblyPath = Path.GetDirectoryName(Assembly.GetAssembly(GetType()).Location);
            var darkNeutralPath = assemblyPath + "\\style-dark-neutral.css";
            if (!File.Exists(darkNeutralPath))
                return "";
            return "<style id=\"npp-reading-dark\" type=\"text/css\">" + File.ReadAllText(darkNeutralPath) + "</style>";
        }

        private string InjectDarkNeutralCss(string html)
        {
            return html.Replace("DARK_NEUTRAL_CSS_PLACEHOLDER", GetDarkNeutralCss());
        }

        private static string InjectMathRenderer(string html, bool forExport)
        {
            html = html.Replace("MATH_RENDERER_HEAD_PLACEHOLDER", forExport ? MATHJAX_HEAD_CDN : MATHJAX_HEAD_LOCAL);
            return html.Replace("WIDGET_SCRIPTS_PLACEHOLDER", WIDGET_SCRIPTS_HEAD);
        }

        private void btnCopyToClipboard_Click(object sender, EventArgs e)
        {
            CopyExportToClipboard();
        }

        public async void ExportToPdf()
        {
            if (webbrowserControl == null) return;

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "pdf files (*.pdf)|*.pdf";
                saveFileDialog.RestoreDirectory = true;
                saveFileDialog.InitialDirectory = Path.GetDirectoryName(currentFilePath);
                saveFileDialog.FileName = Path.GetFileNameWithoutExtension(currentFilePath);
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    bool ok = await webbrowserControl.ExportToPdf(saveFileDialog.FileName);
                    PostPanelResult("export-pdf", ok, ok ? "Saved to " + saveFileDialog.FileName : "The PDF could not be written.");
                }
                else
                {
                    PostPanelResult("export-pdf", false, "Export cancelled.");
                }
            }
        }

        private void btnExportToPdf_Click(object sender, EventArgs e)
        {
            ExportToPdf();
        }
    }
}
