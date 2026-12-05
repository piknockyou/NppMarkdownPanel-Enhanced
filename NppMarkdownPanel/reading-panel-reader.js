/* Reading controls for the NppMarkdownPanel preview: table of contents,
// zoom, width and theme. Npp-owned adapter of the shared reading contract
// (see _theme/reading.json): zoom and width travel as CSS variables that the
// shared theme consumes. Limits mirror the canonical tokens (zoom 0.6-2 step
// 0.1, width 320-2400 step 40); base size and width fall back to the theme
// defaults (16px, 680px). The outline tree hides when the plugin's native
// sidebar is present. The theme row hides when no stock stylesheet was
// preserved. Attaches to the page root, so the plugin's incremental content
// swaps keep it alive. Runs once. */
(() => {
	"use strict";
	const HOST_ID = "npp-reading-controls";
	function start() {
		if (
			!document.body ||
			!document.documentElement ||
			document.getElementById(HOST_ID)
		)
			return;
		const ZOOM_MIN = 0.6,
			ZOOM_MAX = 2.0,
			ZOOM_STEP = 0.1;
		const WIDTH_MIN = 320,
			WIDTH_MAX = 2400,
			WIDTH_STEP = 40;
		let zoom = 1;
		try {
			const hostZoom = parseFloat(hostDefault("zoom"));
			if (Number.isFinite(hostZoom))
				zoom = clamp(hostZoom, ZOOM_MIN, ZOOM_MAX, 1);
			else {
				const savedZoom = parseFloat(localStorage.getItem("npp-reading-zoom"));
				if (Number.isFinite(savedZoom))
					zoom = clamp(savedZoom, ZOOM_MIN, ZOOM_MAX, 1);
			}
		} catch (error) {}
		const probe = document.querySelector(".markdown-body") || document.body;
		const baseSize = parseFloat(getComputedStyle(probe).fontSize) || 16;
		const baseHeight =
			parseFloat(getComputedStyle(probe).lineHeight) || baseSize * 1.6;
		let width =
			parseFloat(
				getComputedStyle(document.documentElement).getPropertyValue(
					"--vsc-reading-width",
				),
			) || 680;
		width = Math.max(WIDTH_MIN, Math.min(WIDTH_MAX, Math.round(width)));
		try {
			const hostWidth = parseInt(hostDefault("width"), 10);
			if (Number.isFinite(hostWidth))
				width = clamp(Math.round(hostWidth), WIDTH_MIN, WIDTH_MAX, 680);
			else {
				const savedWidth = parseInt(
					localStorage.getItem("npp-reading-width"),
					10,
				);
				if (Number.isFinite(savedWidth))
					width = clamp(Math.round(savedWidth), WIDTH_MIN, WIDTH_MAX, 680);
			}
		} catch (error) {}
		const nativeOutline = !!document.getElementById("outline-sidebar");
		const live = !!(window.chrome && window.chrome.webview);
		function exportFlag(key) {
			let value = hostDefault(key);
			if (value === undefined || value === null) {
				try {
					value = localStorage.getItem("npp-reading-" + key);
				} catch (error) {}
			}
			return value === undefined || value === null
				? true
				: String(value) !== "false";
		}
		let exportToc = exportFlag("exportToc");
		let exportSettings = exportFlag("exportSettings");
		const expandedNodes = new WeakSet();
		let activeHeading = null;
		let outlineEntries = new Map();
		const host = document.createElement("div");
		host.id = HOST_ID;
		document.documentElement.appendChild(host);
		if (document.head) {
			const printStyle = document.createElement("style");
			printStyle.setAttribute("media", "print");
			printStyle.textContent =
				"#npp-reading-controls,#outline-sidebar,#outline-toggle{display:none!important}";
			document.head.appendChild(printStyle);
		}
		const root = host.attachShadow({ mode: "open" });
		const style = document.createElement("style");
		const coreStyleText = [
			":host{position:fixed;inset:0;z-index:2147483646;pointer-events:none;font:12px sans-serif;color:var(--ctl-fg);--ctl-bg:#222;--ctl-fg:#ddd;--ctl-link:#8ab4f8;--ctl-border:#555;--ctl-hover:#555;--ctl-focus:#888;--ctl-header:#222;--ctl-input-bg:#333;--ctl-input-fg:#ddd;--ctl-input-border:#666;--ctl-scheme:dark}",
			".control,.panel{position:fixed;pointer-events:auto;background:var(--ctl-bg);color:var(--ctl-fg);border:1px solid var(--ctl-border);border-radius:5px;box-shadow:0 2px 8px #0005}",
			".control{opacity:.68;width:30px;height:30px;box-sizing:border-box;padding:2px;font-size:18px;line-height:1;display:grid;place-items:center;touch-action:none}.control:hover,.control:focus-visible,.control[aria-expanded='true']{opacity:1}",
			".control svg{display:block;width:22px;height:22px}",
			"button,select{font:inherit;color:inherit}button{background:transparent;border:0;border-radius:3px;padding:6px 8px;cursor:pointer}button:hover,button:focus-visible,select:focus-visible{background:var(--ctl-hover);outline:1px solid var(--ctl-focus)}",
			"#outline-toggle{top:8px;left:8px}#settings-toggle{right:12px;bottom:12px}",
			"#outline{top:46px;left:8px;max-height:calc(100vh - 62px);width:min(290px,calc(100vw - 32px));overflow:auto;overscroll-behavior:contain;padding:0;box-sizing:border-box}",
			"#settings{right:12px;bottom:50px;box-sizing:border-box;width:172px;padding:8px}",
			".row{display:grid;grid-template-columns:44px 26px minmax(0,1fr) 26px;align-items:center;gap:2px;margin:3px 0}.row.theme{grid-template-columns:44px minmax(0,1fr)}.row label,.row span:first-child{margin-right:0}#zoom-value,#width-value{justify-self:stretch;text-align:center;font-variant-numeric:tabular-nums}",
			"select,option{color:var(--ctl-input-fg);background:var(--ctl-input-bg);color-scheme:var(--ctl-scheme)}select{flex:1;min-width:0;max-width:150px;border:1px solid var(--ctl-input-border);padding:4px}",
			".outline-header{position:sticky;top:0;z-index:1;display:flex;justify-content:flex-end;background:var(--ctl-header);padding:3px 4px;border-bottom:1px solid var(--ctl-border)}.outline-header button:disabled{opacity:.5;cursor:default}.outline-tree{padding:4px}",
			"ul{list-style:none;margin:0;padding-left:14px}.outline-tree>ul{padding-left:0}li>.item{display:flex;align-items:start}li>.item>.jump{flex:1;min-width:0;text-align:left;overflow-wrap:anywhere}li>.item>.jump[aria-current='location']{color:var(--ctl-link);font-weight:600}li>.item>.expand{flex:none;width:24px;padding-inline:3px}li>.item>.spacer{width:24px;flex:none}",
			"p{margin:4px}[hidden]{display:none!important}",
		].join("\n");
		
		style.textContent = coreStyleText;
		
		root.append(style);
		function makeButton(label, text, parent, action) {
			const button = document.createElement("button");
			button.type = "button";
			button.textContent = text;
			button.setAttribute("aria-label", label);
			button.title = label;
			button.addEventListener("click", action);
			parent.append(button);
			return button;
		}
		function setIcon(button, paths, solid) {
			const ns = "http://www.w3.org/2000/svg";
			const svg = document.createElementNS(ns, "svg");
			svg.setAttribute("viewBox", solid ? "0 0 16 16" : "0 0 24 24");
			svg.setAttribute("fill", solid ? "currentColor" : "none");
			if (!solid) {
				svg.setAttribute("stroke", "currentColor");
				svg.setAttribute("stroke-width", "1.75");
				svg.setAttribute("stroke-linecap", "round");
				svg.setAttribute("stroke-linejoin", "round");
			}
			svg.setAttribute("aria-hidden", "true");
			for (const path of paths) {
				const element = document.createElementNS(ns, "path");
				element.setAttribute("d", path);
				svg.append(element);
			}
			button.append(svg);
		}
		let tocToggle = null,
			toc = null,
			tocTree = null,
			tocHeader = null,
			toggleAll = null;
		
		if (!nativeOutline) {
			tocToggle = makeButton(
				"Toggle table of contents",
				"\u2630",
				root,
				toggleToc,
			);
			tocToggle.id = "outline-toggle";
			tocToggle.className = "control";
			tocToggle.setAttribute("aria-expanded", "false");
			tocToggle.setAttribute("aria-controls", "outline");
			toc = document.createElement("nav");
			toc.id = "outline";
			toc.className = "panel";
			toc.hidden = true;
			toc.setAttribute("aria-label", "Document table of contents");
			root.append(toc);
			tocHeader = document.createElement("div");
			tocHeader.className = "outline-header";
			toc.append(tocHeader);
			toggleAll = makeButton(
				"Expand all sections",
				"Expand all",
				tocHeader,
				() => {
					const entries = [...outlineEntries.values()].filter(
						(entry) => entry.toggle,
					);
					const expand = entries.some((entry) => entry.childList.hidden);
					for (const entry of entries) entry.setExpanded(entry, expand);
					updateAllControl();
				},
			);
			tocTree = document.createElement("div");
			tocTree.className = "outline-tree";
			toc.append(tocTree);
		}
		function updateAllControl() {
			if (!toggleAll) return;
			const entries = [...outlineEntries.values()].filter(
				(entry) => entry.toggle,
			);
			const allExpanded =
				entries.length > 0 && entries.every((entry) => !entry.childList.hidden);
			const label = allExpanded
				? "Collapse all sections"
				: "Expand all sections";
			toggleAll.textContent = allExpanded ? "Collapse all" : "Expand all";
			toggleAll.setAttribute("aria-label", label);
			toggleAll.title = label;
			toggleAll.disabled = !entries.length;
		}

		const settingsToggle = makeButton(
			"Reading settings",
			"\u2699",
			root,
			toggleSettings,
		);
		settingsToggle.id = "settings-toggle";
		settingsToggle.className = "control";
		settingsToggle.setAttribute("aria-expanded", "false");
		settingsToggle.setAttribute("aria-controls", "settings");
		const settings = document.createElement("section");
		settings.id = "settings";
		settings.className = "panel";
		settings.hidden = true;
		settings.setAttribute("aria-label", "Reading settings");
		root.append(settings);

		
		const zoomRow = document.createElement("div");
		zoomRow.className = "row";
		settings.append(zoomRow);
		const zoomLabel = document.createElement("span");
		zoomLabel.textContent = "Zoom";
		zoomRow.append(zoomLabel);
		makeButton("Zoom out", "\u2212", zoomRow, () => setZoom(zoom - ZOOM_STEP));
		const zoomValue = makeButton("Reset zoom", "100%", zoomRow, () =>
			setZoom(1),
		);
		zoomValue.id = "zoom-value";
		makeButton("Zoom in", "+", zoomRow, () => setZoom(zoom + ZOOM_STEP));
		const widthRow = document.createElement("div");
		widthRow.className = "row";
		settings.append(widthRow);
		const widthLabel = document.createElement("span");
		widthLabel.textContent = "Width";
		widthRow.append(widthLabel);
		makeButton("Decrease reading width", "\u2212", widthRow, () =>
			changeWidth(-WIDTH_STEP),
		);
		const widthValue = document.createElement("output");
		widthValue.id = "width-value";
		widthRow.append(widthValue);
		makeButton("Increase reading width", "+", widthRow, () =>
			changeWidth(WIDTH_STEP),
		);
		
		const themeStyle = document.getElementById("npp-reading-theme");
		const stockStyle = document.getElementById("npp-reading-stock");
		const lightStyle = document.getElementById("npp-reading-light");
		const darkStyle = document.getElementById("npp-reading-dark");
		const stockAvailable =
			!!stockStyle && (stockStyle.textContent || "").trim().length > 0;
		const lightAvailable =
			!!lightStyle && (lightStyle.textContent || "").trim().length > 0;
		const darkAvailable =
			!!darkStyle && (darkStyle.textContent || "").trim().length > 0;
		// "vercel" is the owner's dark Vercel theme (npp-reading-theme, always
		// present); "dark" is the generated neutral-dark companion; "default"
		// is the preserved upstream stock stylesheet (a light GitHub-style
		// theme); "light" is the generated light companion. The style elements
		// must never all stay enabled: later ones would win over "vercel" on
		// every fresh load, so applyTheme runs at start.
		const THEME_NAMES = [
			"vercel",
			...(darkAvailable ? ["dark"] : []),
			...(lightAvailable ? ["light"] : []),
			...(stockAvailable ? ["default"] : []),
		];
		function applyTheme(value) {
			const name = THEME_NAMES.includes(value) ? value : "vercel";
			themeStyle.disabled = name !== "vercel";
			if (darkStyle) darkStyle.disabled = name !== "dark";
			if (lightStyle) lightStyle.disabled = name !== "light";
			if (stockStyle) stockStyle.disabled = name !== "default";
			// Image-embedded SVGs resolve their own light/dark rules from
			// the embedding element's used color-scheme (proven: inline SVG
			// instead follows the OS preference), so the active reading
			// theme declares it here for every theme at once. Raw HTML
			// widgets use the same signal for light-dark() plus the data
			// attributes and classes for their own token scales
			// (Claude-style exports). Same set as the VS Code preview.
			const scheme = name === "light" || name === "default" ? "light" : "dark";
			const page = document.documentElement;
			page.style.colorScheme = scheme;
			page.dataset.mode = scheme;
			page.dataset.theme = scheme;
			page.dataset.colorMode = scheme;
			page.classList.toggle("dark", scheme === "dark");
			page.classList.toggle("light", scheme === "light");
			const picker = root.querySelector("#npp-theme");
			if (picker) picker.value = name;
			storeValue("theme", name);
			updateControlTheme();
		}
		
		if (themeStyle && (stockAvailable || lightAvailable)) {
			const themeRow = document.createElement("div");
			themeRow.className = "row theme";
			settings.append(themeRow);
			const themeLabel = document.createElement("label");
			themeLabel.textContent = "Theme";
			themeLabel.htmlFor = "npp-theme";
			themeRow.append(themeLabel);
			const select = document.createElement("select");
			select.id = "npp-theme";
			select.setAttribute("aria-label", "Theme");
			for (const name of THEME_NAMES) {
				const option = document.createElement("option");
				option.value = name;
				option.textContent = name;
				select.append(option);
			}
			select.addEventListener("change", () => applyTheme(select.value));
			themeRow.append(select);
			themeRow.addEventListener(
				"wheel",
				(event) => {
					event.preventDefault();
					event.stopPropagation();
					if (event.deltaY === 0 && event.deltaX === 0) return;
					const names = [...select.options].map((option) => option.value);
					const next =
						names[
							(names.indexOf(select.value) +
								((event.deltaY || event.deltaX) > 0 ? 1 : -1) +
								names.length) %
								names.length
						] || "vercel";
					applyTheme(next);
				},
				{ passive: false },
			);
		}
		
		if (themeStyle) {
			let storedTheme = "vercel";
			try {
				storedTheme =
					hostDefault("theme") ||
					localStorage.getItem("npp-reading-theme") ||
					"vercel";
			} catch (error) {}
			applyTheme(storedTheme);
		}
		
		function toggleToc() {
			if (!toc) return;
			toc.hidden = !toc.hidden;
			tocToggle.setAttribute("aria-expanded", String(!toc.hidden));
			if (!toc.hidden) {
				renderOutline();
				updateActive(true);
			}
		}

		function toggleSettings() {
			settings.hidden = !settings.hidden;
			settingsToggle.setAttribute("aria-expanded", String(!settings.hidden));
		}
		
		function readingIsLight() {
			const picker = root.querySelector("#npp-theme");
			const value = picker ? picker.value : "vercel";
			return value === "light" || value === "default";
		}
		// The controls are application chrome: in the live preview they follow
		// Notepad++'s light or dark mode, and the reading theme colors only the
		// document. A saved page has no application, so it follows its theme.
		function chromeIsLight() {
			const dark = live ? hostDefault("appDark") : undefined;
			return typeof dark === "boolean" ? !dark : readingIsLight();
		}
		function updateControlTheme() {
			const light = chromeIsLight();
			host.style.setProperty("--ctl-link", light ? "#0969DA" : "#8AB4F8");
			host.style.setProperty("--ctl-bg", light ? "#FFFFFF" : "#222222");
			host.style.setProperty("--ctl-fg", light ? "#1F2328" : "#DDDDDD");
			host.style.setProperty("--ctl-border", light ? "#D1D9E0" : "#555555");
			host.style.setProperty("--ctl-hover", light ? "#F6F8FA" : "#555555");
			host.style.setProperty("--ctl-focus", light ? "#0969DA" : "#888888");
			host.style.setProperty("--ctl-header", light ? "#FFFFFF" : "#222222");
			host.style.setProperty("--ctl-input-bg", light ? "#FFFFFF" : "#333333");
			host.style.setProperty("--ctl-input-fg", light ? "#1F2328" : "#DDDDDD");
			host.style.setProperty(
				"--ctl-input-border",
				light ? "#D1D9E0" : "#666666",
			);
			host.style.setProperty("--ctl-ok", light ? "#1A7F37" : "#3FB950");
			host.style.setProperty("--ctl-fail", light ? "#CF222E" : "#F85149");
			host.style.setProperty("--ctl-scheme", light ? "light" : "dark");
			host.style.colorScheme = light ? "light" : "dark";
		}
		
		function stepHeading(direction) {
			const items = headings();
			if (!items.length) return;
			const ordered = items
				.slice()
				.sort((a, b) =>
					a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING
						? -1
						: 1,
				);
			let index = ordered.indexOf(activeHeading);
			if (index < 0) {
				let best = 0,
					bestTop = Infinity;
				for (let i = 0; i < ordered.length; i++) {
					const top = Math.abs(ordered[i].getBoundingClientRect().top - 80);
					if (top < bestTop) {
						bestTop = top;
						best = i;
					}
				}
				index = best;
			} else {
				index = Math.max(0, Math.min(ordered.length - 1, index + direction));
			}
			ordered[index].scrollIntoView({ block: "start" });
			activeHeading = ordered[index];
			if (toc && !toc.hidden) updateActive(true);
		}

		if (tocToggle)
			tocToggle.addEventListener(
				"wheel",
				(event) => {
					event.preventDefault();
					event.stopPropagation();
					if (event.deltaY === 0 && event.deltaX === 0) return;
					stepHeading((event.deltaY || event.deltaX) > 0 ? 1 : -1);
				},
				{ passive: false },
			);

		settingsToggle.addEventListener(
			"wheel",
			(event) => {
				event.preventDefault();
				event.stopPropagation();
				if (event.deltaY === 0 && event.deltaX === 0) return;
				setZoom(
					zoom + ((event.deltaY || event.deltaX) > 0 ? -ZOOM_STEP : ZOOM_STEP),
				);
			},
			{ passive: false },
		);

		if (toc)
			toc.addEventListener("wheel", (event) => event.stopPropagation(), {
				passive: true,
			});

		settings.addEventListener("wheel", (event) => event.stopPropagation(), {
			passive: true,
		});

		zoomRow.addEventListener(
			"wheel",
			(event) => {
				event.preventDefault();
				event.stopPropagation();
				if (event.deltaY === 0 && event.deltaX === 0) return;
				setZoom(
					zoom + ((event.deltaY || event.deltaX) > 0 ? -ZOOM_STEP : ZOOM_STEP),
				);
			},
			{ passive: false },
		);
		widthRow.addEventListener(
			"wheel",
			(event) => {
				event.preventDefault();
				event.stopPropagation();
				if (event.deltaY === 0 && event.deltaX === 0) return;
				changeWidth(
					(event.deltaY || event.deltaX) > 0 ? -WIDTH_STEP : WIDTH_STEP,
				);
			},
			{ passive: false },
		);
		
		function hostDefault(key) {
			try {
				const defaults = window.nppReadingDefaults || {};
				if (defaults[key] === undefined || defaults[key] === null)
					return undefined;
				return defaults[key];
			} catch (error) {
				return undefined;
			}
		}
		function clamp(value, min, max, fallback) {
			const number = Number(value);
			return Number.isFinite(number)
				? Math.max(min, Math.min(max, number))
				: fallback;
		}
		function storeValue(key, value) {
			try {
				localStorage.setItem("npp-reading-" + key, String(value));
			} catch (error) {}
			
		}
		
		function zoomScroller() {
			// The pane that actually scrolls: the document in the plain
			// template, possibly the reading pane in the outline template.
			const probe = document.querySelector(".markdown-body");
			for (
				let parent = probe ? probe.parentElement : null;
				parent && parent !== document.body;
				parent = parent.parentElement
			) {
				const overflow = getComputedStyle(parent).overflowY;
				if (
					/(auto|scroll|overlay)/.test(overflow) &&
					parent.scrollHeight > parent.clientHeight + 1
				)
					return parent;
			}
			return document.scrollingElement;
		}
		function setZoom(value) {
			const next = Math.round(clamp(value, ZOOM_MIN, ZOOM_MAX, 1) * 10) / 10;
			if (next === zoom) return;
			// Decouple zoom from scroll: pin the reading position across the
			// reflow. Holding a fixed scroll offset while the font size (and
			// with it every line break) changes moves the text under the
			// cursor, which reads as the zoom dragging the page along.
			const scroller = zoomScroller();
			const maxBefore = scroller
				? scroller.scrollHeight - scroller.clientHeight
				: 0;
			const ratio =
				scroller && maxBefore > 0 ? scroller.scrollTop / maxBefore : 0;
			zoom = next;
			storeValue("zoom", zoom);
			renderConfig();
			if (scroller) {
				const maxAfter = scroller.scrollHeight - scroller.clientHeight;
				if (maxAfter > 0)
					scroller.scrollTop = Math.min(
						Math.max(ratio * maxAfter, 0),
						maxAfter,
					);
			}
		}
		function changeWidth(delta) {
			width = Math.round(clamp(width + delta, WIDTH_MIN, WIDTH_MAX, 680));
			storeValue("width", width);
			renderConfig();
		}
		
		function renderConfig() {
			const vars = document.documentElement.style;
			vars.setProperty("--vsc-reading-width", width + "px");
			vars.setProperty("--vsc-reading-font-size", baseSize * zoom + "px");
			vars.setProperty(
				"--vsc-reading-line-height",
				String(baseHeight / baseSize),
			);
			
			widthValue.textContent = width + " px";
			zoomValue.textContent = Math.round(zoom * 100) + "%";
			
			updateControlTheme();
		}
		
		function headings() {
			return [
				...document.querySelectorAll(
					".markdown-body h1,.markdown-body h2,.markdown-body h3,.markdown-body h4,.markdown-body h5,.markdown-body h6",
				),
			].filter((h) => h.getClientRects().length);
		}
		function titleOf(heading) {
			return (
				(heading.textContent || "").replace(/\s+/g, " ").trim() || "(untitled)"
			);
		}
		function renderOutline() {
			if (!tocTree) return;
			const items = headings();
			const scrollTop = toc.scrollTop;
			tocTree.replaceChildren();
			outlineEntries = new Map();
			if (!items.length) {
				activeHeading = null;
				const message = document.createElement("p");
				message.textContent = "No headings";
				tocTree.append(message);
				updateAllControl();
				return;
			}
			const tree = [];
			const stack = [];
			for (const heading of items) {
				const level = Math.max(
					1,
					Math.min(6, Number(heading.tagName.slice(1)) || 1),
				);
				const item = { heading, level, children: [], parent: null };
				while (stack.length && stack[stack.length - 1].level >= level)
					stack.pop();
				item.parent = stack.length ? stack[stack.length - 1] : null;
				(stack.length ? stack[stack.length - 1].children : tree).push(item);
				stack.push(item);
			}
			function setExpanded(node, expanded) {
				node.childList.hidden = !expanded;
				if (expanded) expandedNodes.add(node.heading);
				else expandedNodes.delete(node.heading);
				node.toggle.textContent = expanded ? "\u25BE" : "\u25B8";
				node.toggle.setAttribute("aria-expanded", String(expanded));
				const label =
					(expanded ? "Collapse " : "Expand ") + titleOf(node.heading);
				node.toggle.setAttribute("aria-label", label);
				node.toggle.title = label;
			}
			function list(nodes) {
				const ul = document.createElement("ul");
				for (const node of nodes) {
					const li = document.createElement("li"),
						row = document.createElement("div");
					row.className = "item";
					li.append(row);
					ul.append(li);
					if (node.children.length) {
						const expanded = expandedNodes.has(node.heading);
						const children = list(node.children);
						children.hidden = !expanded;
						const toggle = makeButton(
							(expanded ? "Collapse " : "Expand ") + titleOf(node.heading),
							expanded ? "\u25BE" : "\u25B8",
							row,
							() => {
								setExpanded(node, children.hidden);
								updateAllControl();
							},
						);
						node.childList = children;
						node.toggle = toggle;
						node.setExpanded = setExpanded;
						toggle.className = "expand";
						toggle.setAttribute("aria-expanded", String(expanded));
						li.append(children);
					} else {
						const spacer = document.createElement("span");
						spacer.className = "spacer";
						row.append(spacer);
					}
					const jump = makeButton(
						titleOf(node.heading),
						titleOf(node.heading),
						row,
						() => {
							node.heading.scrollIntoView({ block: "start" });
						},
					);
					jump.className = "jump";
					node.jump = jump;
					outlineEntries.set(node.heading, node);
				}
				return ul;
			}
			tocTree.append(list(tree));
			toc.scrollTop = scrollTop;
			updateAllControl();
			updateActive();
		}
		function scrollRoot(heading) {
			for (
				let parent = heading.parentElement;
				parent && parent !== document.body;
				parent = parent.parentElement
			) {
				const overflow = getComputedStyle(parent).overflowY;
				if (
					/(auto|scroll|overlay)/.test(overflow) &&
					parent.scrollHeight > parent.clientHeight + 1
				)
					return parent;
			}
			return document.scrollingElement;
		}
		function updateActive(force = false) {
			if (!toc || toc.hidden || !outlineEntries.size) return;
			const items = [...outlineEntries.keys()].sort((a, b) =>
				a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING
					? -1
					: 1,
			);
			const scroller = scrollRoot(items[0]);
			const viewport = !scroller || scroller === document.scrollingElement;
			const threshold =
				(viewport ? 0 : Math.max(0, scroller.getBoundingClientRect().top)) + 80;
			let next = items[0];
			for (const heading of items) {
				if (heading.getBoundingClientRect().top <= threshold) next = heading;
				else break;
			}
			const atBottom =
				scroller &&
				scroller.scrollHeight > scroller.clientHeight + 1 &&
				scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 2;
			if (atBottom) next = items[items.length - 1];
			const changed = next !== activeHeading;
			activeHeading = next;
			for (const [heading, entry] of outlineEntries) {
				if (heading === next)
					entry.jump.setAttribute("aria-current", "location");
				else entry.jump.removeAttribute("aria-current");
			}
			if (!changed && !force) return;
			const path = new Set();
			for (let node = outlineEntries.get(next); node; node = node.parent)
				path.add(node.heading);
			for (const entry of outlineEntries.values()) {
				if (entry.toggle) entry.setExpanded(entry, path.has(entry.heading));
			}
			updateAllControl();
			const current = outlineEntries.get(next).jump.getBoundingClientRect(),
				bounds = toc.getBoundingClientRect();
			const top = bounds.top + tocHeader.getBoundingClientRect().height;
			if (current.top < top) toc.scrollTop += current.top - top;
			else if (current.bottom > bounds.bottom)
				toc.scrollTop += current.bottom - bounds.bottom;
		}
		
		root.addEventListener("keydown", (event) => {
			if (event.key !== "Escape") return;
			let moved = false;
			if (toc && !toc.hidden) {
				toc.hidden = true;
				tocToggle.setAttribute("aria-expanded", "false");
				tocToggle.focus();
				moved = true;
			}
			
			if (!settings.hidden && !moved) {
				settings.hidden = true;
				settingsToggle.setAttribute("aria-expanded", "false");
				settingsToggle.focus();
			}
			
		});
		
		let scrollFrame = 0;
		window.addEventListener(
			"scroll",
			(event) => {
				if (
					!toc ||
					toc.hidden ||
					event.composedPath().includes(host) ||
					scrollFrame
				)
					return;
				scrollFrame = requestAnimationFrame(() => {
					scrollFrame = 0;
					updateActive();
				});
			},
			true,
		);
		
		let timer;
		
		new MutationObserver(() => {
			if (toc && !toc.hidden) {
				clearTimeout(timer);
				timer = setTimeout(renderOutline, 150);
			}
		}).observe(document.body, {
			childList: true,
			characterData: true,
			subtree: true,
		});
		
		// A saved reader carries only the controls its export settings allowed.
		if (!live) {
			
			if (!exportToc && tocToggle) {
				tocToggle.remove();
				toc.remove();
			}

			if (!exportSettings) {
				settingsToggle.remove();
				settings.remove();
			}
			
		}
		renderConfig();
	}
	if (document.readyState === "loading")
		document.addEventListener("DOMContentLoaded", start, { once: true });
	else start();
})();
