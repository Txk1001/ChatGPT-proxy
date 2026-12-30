namespace ChatGptProxy.App
{
    public static class ConsoleAssets
    {
        public static string GetIndexHtml()
        {
            return @"<!DOCTYPE html>
<html lang=""zh-CN"" data-theme=""dark"">
<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <title>ChatGPT-proxy</title>
  <style>
    :root {
      --s1: 4px;
      --s2: 8px;
      --s3: 12px;
      --s4: 16px;
      --s5: 20px;
      --s6: 24px;
      --s8: 32px;
      --radius: 6px;
      --toc-width: 176px;
      --drawer-width: min(42vw, 480px);

      --agp-bg: #ffffff;
      --agp-bg-2: #f6f7f9;
      --agp-bg-3: #eef0f3;
      --agp-fg: #1f2328;
      --agp-fg-2: #59636e;
      --agp-fg-3: #818b98;
      --agp-line: #e3e6ea;
      --agp-line-strong: #d0d7de;
      --agp-accent: #2a78d6;
      --agp-accent-soft: rgba(42, 120, 214, 0.12);
      --agp-on-accent: #ffffff;
      --agp-ok: #1a7f5a;
      --agp-ok-soft: rgba(27, 175, 122, 0.14);
      --agp-warn: #b45309;
      --agp-warn-soft: rgba(217, 119, 6, 0.14);
      --agp-err: #c62828;
      --agp-err-soft: rgba(220, 38, 38, 0.1);
      --agp-hover: rgba(15, 23, 42, 0.05);
      --agp-shadow: rgba(15, 23, 42, 0.14);
      color-scheme: light;
    }

    :root[data-theme=""dark""] {
      --agp-bg: #1e2227;
      --agp-bg-2: #23272e;
      --agp-bg-3: #2c313a;
      --agp-fg: #d7dae0;
      --agp-fg-2: #a2a9b4;
      --agp-fg-3: #7d8590;
      --agp-line: #323840;
      --agp-line-strong: #3d444e;
      --agp-accent: #5aa2ff;
      --agp-accent-soft: rgba(90, 162, 255, 0.16);
      --agp-on-accent: #0b1220;
      --agp-ok: #3ddc97;
      --agp-ok-soft: rgba(61, 220, 151, 0.14);
      --agp-warn: #f5b454;
      --agp-warn-soft: rgba(245, 180, 84, 0.14);
      --agp-err: #ff7b72;
      --agp-err-soft: rgba(255, 123, 114, 0.14);
      --agp-hover: rgba(255, 255, 255, 0.06);
      --agp-shadow: rgba(0, 0, 0, 0.45);
      color-scheme: dark;
    }

    * { box-sizing: border-box; }
    [hidden] { display: none !important; }
    html, body { margin: 0; padding: 0; height: 100%; }

    body {
      font-family: ""Segoe UI Variable"", ""Segoe UI"", ""Microsoft YaHei UI"", system-ui, sans-serif;
      font-size: 13px;
      color: var(--agp-fg);
      background: var(--agp-bg);
      line-height: 1.5;
    }

    .app {
      display: flex;
      flex-direction: column;
      height: 100vh;
      overflow: hidden;
    }

    :focus-visible {
      outline: 2px solid var(--agp-accent);
      outline-offset: 2px;
    }

    code, .mono {
      font-family: ""Cascadia Code"", ""JetBrains Mono"", Consolas, monospace;
      font-size: 12px;
    }

    /* ---------- Topbar ---------- */
    .topbar {
      display: flex;
      align-items: center;
      gap: var(--s3);
      padding: var(--s3) var(--s5);
      border-bottom: 1px solid var(--agp-line);
      background: var(--agp-bg);
      flex: none;
      z-index: 5;
      flex-wrap: wrap;
    }

    .brand {
      display: flex;
      align-items: center;
      gap: var(--s3);
      min-width: 180px;
      flex: 1;
    }

    .brand-icon {
      width: 28px;
      height: 28px;
      border-radius: 6px;
      background: linear-gradient(135deg, #5aa2ff, #3ddc97);
      color: #0b1220;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex: none;
    }

    .brand-text { min-width: 0; }
    .brand h1 { font-size: 15px; font-weight: 600; margin: 0; line-height: 1.25; }
    .brand .path {
      display: block;
      color: var(--agp-fg-2);
      font-size: 12px;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .actions {
      display: flex;
      align-items: center;
      gap: var(--s2);
      flex-wrap: wrap;
    }

    .pick-wrap {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      height: 26px;
      padding: 0 8px;
      border: 1px solid var(--agp-line-strong);
      border-radius: var(--radius);
      background: var(--agp-bg-2);
      color: var(--agp-fg);
    }

    .pick-select {
      border: none;
      background: transparent;
      color: inherit;
      font: inherit;
      font-size: 12px;
      outline: none;
      cursor: pointer;
    }

    .pick-select option {
      background: var(--agp-bg-2);
      color: var(--agp-fg);
    }

    .dirty-badge {
      display: inline-flex;
      align-items: center;
      gap: var(--s1);
      color: var(--agp-fg-2);
      font-size: 12px;
      margin-right: 4px;
    }

    .dirty-badge .dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: var(--agp-accent);
    }

    /* ---------- Buttons ---------- */
    .btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 6px;
      min-height: 26px;
      padding: 3px 12px;
      border: 1px solid transparent;
      border-radius: 4px;
      font: inherit;
      font-size: 12.5px;
      font-weight: 500;
      cursor: pointer;
      white-space: nowrap;
      transition: background 0.14s ease, border-color 0.14s ease;
    }

    .btn.primary {
      background: var(--agp-accent);
      color: var(--agp-on-accent);
      font-weight: 600;
    }

    .btn.primary:hover:not(:disabled) {
      filter: brightness(0.92);
    }

    .btn.secondary {
      background: var(--agp-bg-3);
      color: var(--agp-fg);
      border-color: var(--agp-line-strong);
    }

    .btn.secondary:hover:not(:disabled) {
      background: var(--agp-hover);
      border-color: var(--agp-accent);
    }

    .btn.danger {
      background: var(--agp-err-soft);
      color: var(--agp-err);
      border-color: var(--agp-err);
    }

    .btn:disabled {
      opacity: 0.48;
      cursor: default;
    }

    .btn.primary.attention:not(:disabled) {
      animation: agp-breathe-btn 1.5s ease-in-out 3;
    }

    @keyframes agp-breathe-btn {
      50% { box-shadow: 0 0 0 3px var(--agp-accent-soft); }
    }

    .icon-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 28px;
      height: 26px;
      padding: 0;
      border: 1px solid transparent;
      border-radius: var(--radius);
      background: transparent;
      color: var(--agp-fg-2);
      cursor: pointer;
      font: inherit;
      font-weight: 600;
    }

    .icon-btn:hover:not(:disabled),
    .icon-btn[aria-expanded=""true""] {
      background: var(--agp-hover);
      color: var(--agp-fg);
      border-color: var(--agp-line);
    }

    .link-btn {
      background: none;
      border: none;
      padding: 0;
      font: inherit;
      font-size: 12px;
      color: var(--agp-accent);
      cursor: pointer;
    }

    .link-btn:hover { text-decoration: underline; }

    /* ---------- Statusband ---------- */
    .statusband {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--s2);
      padding: var(--s2) var(--s5);
      border-bottom: 1px solid var(--agp-line);
      background: var(--agp-bg-2);
      flex: none;
    }

    .chip {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 2px 10px;
      border: 1px solid var(--agp-line);
      border-radius: 12px;
      font-size: 12px;
      color: var(--agp-fg);
      background: var(--agp-bg);
      max-width: 100%;
    }

    .chip-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: var(--agp-fg-3);
      flex: none;
    }

    .chip.ok .chip-dot { background: var(--agp-ok); }
    .chip.warn .chip-dot { background: var(--agp-warn); }
    .chip.err .chip-dot { background: var(--agp-err); }
    .chip.muted { color: var(--agp-fg-2); }

    /* ---------- Body: TOC + Content + Drawer ---------- */
    .body {
      flex: 1;
      display: flex;
      min-height: 0;
      overflow: hidden;
    }

    .toc {
      width: var(--toc-width);
      flex: none;
      padding: var(--s4) 0;
      border-right: 1px solid var(--agp-line);
      background: var(--agp-bg-2);
      overflow-y: auto;
    }

    .toc a {
      display: flex;
      align-items: center;
      gap: var(--s2);
      padding: 7px var(--s4) 7px calc(var(--s4) - 2px);
      border-left: 2px solid transparent;
      color: var(--agp-fg-2);
      text-decoration: none;
      font-size: 13px;
      cursor: pointer;
    }

    .toc a:hover {
      color: var(--agp-fg);
      background: var(--agp-hover);
    }

    .toc a.active {
      color: var(--agp-fg);
      font-weight: 600;
      border-left-color: var(--agp-accent);
      background: var(--agp-accent-soft);
    }

    .toc .toc-count {
      margin-left: auto;
      min-width: 18px;
      padding: 0 5px;
      border-radius: 9px;
      font-size: 11px;
      text-align: center;
      color: var(--agp-accent);
      background: var(--agp-accent-soft);
    }

    .toc .toc-count.err {
      color: var(--agp-err);
      background: var(--agp-err-soft);
    }

    .content {
      flex: 1;
      min-width: 0;
      overflow-y: auto;
      padding: var(--s2) 0 var(--s8);
      background: var(--agp-bg);
      scroll-behavior: smooth;
    }

    .section {
      padding: var(--s4) var(--s6) var(--s2);
    }

    .section-title {
      display: flex;
      align-items: center;
      gap: var(--s2);
      margin: 0 0 var(--s2);
      padding-bottom: var(--s2);
      border-bottom: 1px solid var(--agp-line);
      max-width: 760px;
      font-size: 13.5px;
      font-weight: 600;
      color: var(--agp-fg);
    }

    /* ---------- Settings Rows ---------- */
    .setting {
      position: relative;
      padding: var(--s3) var(--s3) var(--s3) var(--s4);
      border-radius: var(--radius);
      max-width: 760px;
    }

    .setting:hover { background: var(--agp-hover); }

    .setting.modified::before {
      content: """";
      position: absolute;
      left: 4px;
      top: var(--s3);
      bottom: var(--s3);
      width: 2px;
      border-radius: 1px;
      background: var(--agp-accent);
    }

    .setting-head {
      display: flex;
      align-items: baseline;
      gap: var(--s2);
      flex-wrap: wrap;
    }

    .setting-title { font-weight: 600; }
    .setting-key { color: var(--agp-fg-3); font-size: 11.5px; }
    .setting-desc { color: var(--agp-fg-2); margin: 2px 0 var(--s2); max-width: 660px; font-size: 12.5px; }
    .setting-control { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s2); }

    /* ---------- Form Controls ---------- */
    .input, .select {
      height: 28px;
      padding: 3px 8px;
      border: 1px solid var(--agp-line-strong);
      border-radius: 4px;
      background: var(--agp-bg-2);
      color: var(--agp-fg);
      font: inherit;
      min-width: 0;
    }

    .input:focus, .select:focus {
      outline: none;
      border-color: var(--agp-accent);
    }

    .input.w-s { width: 108px; }
    .input.w-m { width: 220px; }
    .input.w-l { width: 380px; max-width: 100%; }
    .select { min-width: 230px; cursor: pointer; }
    .select option { background: var(--agp-bg-2); color: var(--agp-fg); }

    .field-inline {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      color: var(--agp-fg-2);
      font-size: 12.5px;
    }

    .secret-wrap {
      display: inline-flex;
      align-items: center;
      gap: 4px;
    }

    .check {
      display: inline-flex;
      align-items: center;
      gap: var(--s2);
      cursor: pointer;
      user-select: none;
    }

    .check input { position: absolute; opacity: 0; width: 1px; height: 1px; }

    .check .box {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 17px;
      height: 17px;
      border: 1px solid var(--agp-line-strong);
      border-radius: 3px;
      background: var(--agp-bg-2);
      color: var(--agp-accent);
      flex: none;
    }

    .check .box svg { display: none; }
    .check input:checked + .box {
      border-color: var(--agp-accent);
      background: var(--agp-accent-soft);
    }
    .check input:checked + .box svg { display: block; }
    .check input:focus-visible + .box { outline: 2px solid var(--agp-accent); outline-offset: 1px; }

    /* Segmented */
    .segmented {
      display: inline-flex;
      border: 1px solid var(--agp-line-strong);
      border-radius: 4px;
      overflow: hidden;
      background: var(--agp-bg-2);
    }

    .segmented button {
      min-width: 82px;
      height: 28px;
      padding: 0 12px;
      border: none;
      background: transparent;
      color: var(--agp-fg-2);
      font: inherit;
      cursor: pointer;
    }

    .segmented button + button { border-left: 1px solid var(--agp-line); }
    .segmented button:hover { background: var(--agp-hover); color: var(--agp-fg); }
    .segmented button[aria-checked=""true""] {
      background: var(--agp-accent-soft);
      color: var(--agp-fg);
      box-shadow: inset 0 0 0 1px var(--agp-accent);
      font-weight: 600;
    }

    /* Presets */
    .presets { display: inline-flex; flex-wrap: wrap; gap: 6px; margin-top: 6px; width: 100%; }
    .preset {
      padding: 2px 10px;
      height: 24px;
      border: 1px solid var(--agp-line-strong);
      border-radius: 12px;
      background: transparent;
      color: var(--agp-fg-2);
      font: inherit;
      font-size: 12px;
      cursor: pointer;
    }
    .preset:hover, .preset[aria-pressed=""true""] {
      color: var(--agp-fg);
      border-color: var(--agp-accent);
      background: var(--agp-accent-soft);
    }

    /* Tags */
    .tags {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 6px;
      width: 100%;
      max-width: 640px;
      min-height: 32px;
      padding: 4px;
      border: 1px solid var(--agp-line-strong);
      border-radius: 4px;
      background: var(--agp-bg-2);
      cursor: text;
    }

    .tags:focus-within { border-color: var(--agp-accent); }
    .tag {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      height: 22px;
      padding: 0 4px 0 8px;
      border-radius: 3px;
      background: var(--agp-accent-soft);
      color: var(--agp-fg);
      font-size: 12px;
    }
    .tag button {
      border: none;
      background: transparent;
      color: var(--agp-fg-2);
      cursor: pointer;
      padding: 0 4px;
      font-size: 13px;
      line-height: 1;
    }
    .tag button:hover { color: var(--agp-err); }
    .tags input {
      flex: 1;
      min-width: 140px;
      height: 22px;
      border: none;
      outline: none;
      background: transparent;
      color: var(--agp-fg);
      font: inherit;
      font-size: 12.5px;
    }

    /* Probe & Scan */
    .probe-result {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      font-size: 12.5px;
      color: var(--agp-fg-2);
    }
    .probe-result.ok { color: var(--agp-ok); }
    .probe-result.fail { color: var(--agp-err); }

    .scan-list { display: flex; flex-wrap: wrap; gap: var(--s2); margin-top: 6px; width: 100%; }
    .scan-chip {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      height: 28px;
      padding: 0 10px;
      border: 1px solid var(--agp-line-strong);
      border-radius: var(--radius);
      background: var(--agp-bg-2);
      color: var(--agp-fg);
      font: inherit;
      font-size: 12px;
      cursor: pointer;
    }
    .scan-chip:hover { border-color: var(--agp-accent); background: var(--agp-hover); }
    .scan-chip.current { border-color: var(--agp-ok); background: var(--agp-ok-soft); }
    .scan-type { font-weight: 600; color: var(--agp-accent); }
    .scan-action { color: var(--agp-fg-2); }

    /* Doctor list */
    .doctor-list {
      display: flex;
      flex-direction: column;
      gap: 8px;
      max-width: 760px;
      margin-top: 10px;
    }
    .doc-item {
      padding: 10px 12px;
      border: 1px solid var(--agp-line);
      border-left-width: 3px;
      border-radius: var(--radius);
      background: var(--agp-bg-2);
    }
    .doc-item.ok { border-left-color: var(--agp-ok); }
    .doc-item.warn { border-left-color: var(--agp-warn); }
    .doc-item.fail { border-left-color: var(--agp-err); }
    .doc-item.info { border-left-color: var(--agp-accent); }
    .doc-head { display: flex; align-items: center; gap: 8px; font-weight: 600; margin-bottom: 3px; }
    .doc-badge {
      padding: 1px 6px;
      border-radius: 4px;
      font-size: 11px;
      font-weight: 700;
      text-transform: uppercase;
    }
    .doc-item.ok .doc-badge { background: var(--agp-ok-soft); color: var(--agp-ok); }
    .doc-item.warn .doc-badge { background: var(--agp-warn-soft); color: var(--agp-warn); }
    .doc-item.fail .doc-badge { background: var(--agp-err-soft); color: var(--agp-err); }
    .doc-item.info .doc-badge { background: var(--agp-accent-soft); color: var(--agp-accent); }
    .doc-detail { font-size: 12.5px; color: var(--agp-fg-2); word-break: break-word; }
    .doc-sug { font-size: 12px; color: var(--agp-warn); margin-top: 4px; }

    /* Logs */
    .log-box {
      max-width: 760px;
      border: 1px solid var(--agp-line);
      border-radius: var(--radius);
      background: var(--agp-bg-2);
      overflow: hidden;
      margin-top: 10px;
    }
    .tunnel-table-wrap { max-height: 220px; overflow: auto; }
    table.tunnel-table { width: 100%; border-collapse: collapse; font-size: 12px; }
    table.tunnel-table th, table.tunnel-table td {
      text-align: left;
      padding: 6px 10px;
      border-bottom: 1px solid var(--agp-line);
      white-space: nowrap;
    }
    table.tunnel-table th {
      position: sticky;
      top: 0;
      background: var(--agp-bg-3);
      color: var(--agp-fg-2);
      font-weight: 600;
    }
    table.tunnel-table td.wrap { white-space: normal; word-break: break-all; }
    .st-ok { color: var(--agp-ok); font-weight: 600; }
    .st-err { color: var(--agp-err); font-weight: 600; }
    .st-muted { color: var(--agp-fg-2); }

    pre.term {
      margin: 0;
      padding: 10px 12px;
      max-height: 240px;
      overflow: auto;
      font-family: ""Cascadia Code"", Consolas, monospace;
      font-size: 11.5px;
      line-height: 1.5;
      color: var(--agp-fg);
      white-space: pre-wrap;
      word-break: break-all;
    }

    /* Drawer */
    .drawer {
      width: var(--drawer-width);
      flex: none;
      display: flex;
      flex-direction: column;
      border-left: 1px solid var(--agp-line);
      background: var(--agp-bg-2);
      min-height: 0;
    }
    .drawer-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: var(--s2);
      padding: var(--s2) var(--s3);
      border-bottom: 1px solid var(--agp-line);
      font-weight: 600;
    }
    .drawer pre.code {
      flex: 1;
      margin: 0;
      padding: var(--s3);
      overflow: auto;
      font-family: ""Cascadia Code"", Consolas, monospace;
      font-size: 12px;
      line-height: 1.55;
      white-space: pre;
    }

    /* Banner & Modal & Toast */
    .banner {
      display: flex;
      align-items: center;
      gap: var(--s3);
      padding: var(--s2) var(--s5);
      border-bottom: 1px solid var(--agp-err);
      background: var(--agp-err-soft);
      color: var(--agp-fg);
      flex: none;
    }
    .banner .banner-text { flex: 1; min-width: 0; font-size: 12.5px; }

    .agp-confirm {
      position: fixed;
      inset: 0;
      z-index: 1000;
      display: grid;
      place-items: center;
      padding: 16px;
      background: rgba(0, 0, 0, 0.45);
    }
    .agp-confirm-box {
      width: min(420px, 100%);
      padding: 20px 20px 16px;
      border: 1px solid var(--agp-line-strong);
      border-radius: 10px;
      background: var(--agp-bg);
      color: var(--agp-fg);
      box-shadow: 0 12px 32px var(--agp-shadow);
    }
    .agp-confirm-box h2 { margin: 0 0 8px; font-size: 15px; }
    .agp-confirm-box p { margin: 0 0 16px; color: var(--agp-fg-2); line-height: 1.6; }
    .agp-confirm-actions { display: flex; justify-content: flex-end; gap: 8px; }

    .toasts {
      position: fixed;
      right: var(--s4);
      bottom: var(--s4);
      display: flex;
      flex-direction: column;
      gap: var(--s2);
      z-index: 900;
      pointer-events: none;
    }
    .toast {
      max-width: 420px;
      padding: 8px 14px;
      border: 1px solid var(--agp-line-strong);
      border-radius: var(--radius);
      background: var(--agp-bg-2);
      color: var(--agp-fg);
      box-shadow: 0 4px 16px var(--agp-shadow);
      pointer-events: auto;
      font-size: 12.5px;
    }
    .toast.err { border-color: var(--agp-err); color: var(--agp-err); }
    .toast.ok { border-color: var(--agp-ok); }

    @media (max-width: 760px) {
      .body { flex-direction: column; }
      .toc {
        width: auto;
        display: flex;
        overflow-x: auto;
        padding: 0 var(--s3);
        border-right: none;
        border-bottom: 1px solid var(--agp-line);
      }
      .toc a {
        border-left: none;
        border-bottom: 2px solid transparent;
        padding: 8px 12px;
        white-space: nowrap;
      }
      .toc a.active { border-bottom-color: var(--agp-accent); }
      .section { padding: var(--s3); }
      .drawer { position: fixed; inset: 0 0 0 auto; width: min(100vw, 480px); z-index: 20; }
      .brand .path { display: none; }
    }
  </style>
</head>
<body>
  <div class=""app"">
    <header class=""topbar"">
      <div class=""brand"">
        <span class=""brand-icon"" aria-hidden=""true"">
          <svg width=""16"" height=""16"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4"" stroke-linecap=""round"" stroke-linejoin=""round"">
            <path d=""M4 17l6-10h10""/><polyline points=""16 3 20 7 16 11""/><circle cx=""4"" cy=""17"" r=""2""/><circle cx=""18"" cy=""17"" r=""2""/><line x1=""7"" y1=""17"" x2=""15"" y2=""17""/>
          </svg>
        </span>
        <div class=""brand-text"">
          <h1>ChatGPT-proxy</h1>
          <span class=""path"" id=""configPathLabel"">-</span>
        </div>
      </div>

      <div class=""actions"">
        <span class=""dirty-badge"" id=""dirtyBadge"" hidden>
          <span class=""dot""></span>
          <span data-i18n=""unsaved"">未保存</span>
        </span>
        <label class=""pick-wrap"" title=""Language"">
          <select class=""pick-select"" id=""uiLangSelect"">
            <option value=""auto"">Auto</option>
            <option value=""zh-cn"">简体中文</option>
            <option value=""en"">English</option>
          </select>
        </label>
        <label class=""pick-wrap"" title=""Theme"">
          <select class=""pick-select"" id=""uiThemeSelect"">
            <option value=""system"">System</option>
            <option value=""dark"">Dark</option>
            <option value=""light"">Light</option>
          </select>
        </label>
        <button type=""button"" class=""btn secondary"" id=""btnTopReset"" data-i18n=""btnResetDefaults"">默认</button>
        <button type=""button"" class=""btn secondary"" id=""btnTopRestore"" data-i18n=""btnRestoreShort"">还原</button>
        <button type=""button"" class=""btn secondary"" id=""btnTopSave"" data-i18n=""btnSave"">保存</button>
        <button type=""button"" class=""icon-btn"" id=""btnToggleDrawer"" aria-expanded=""false"" title=""JSON"">{}</button>
        <button type=""button"" class=""btn primary"" id=""btnTopLaunch"" data-i18n=""btnLaunchMain"">启动代理并运行 ChatGPT</button>
      </div>
    </header>

    <div class=""banner"" id=""killBanner"" hidden>
      <div class=""banner-text"">
        <strong data-i18n=""killBannerTitle"">Kill Switch 熔断保护生效中：</strong>
        <span id=""killBannerReason""></span>
      </div>
      <button type=""button"" class=""btn danger"" id=""btnBannerResetBreaker"" data-i18n=""btnResetBreaker"">解除熔断</button>
    </div>

    <div class=""statusband"" id=""statusBand"">
      <span class=""chip muted"" id=""chipBridge"">
        <span class=""chip-dot""></span>
        <span id=""chipBridgeText"">Bridge: ...</span>
        <button type=""button"" class=""link-btn"" id=""btnChipBridgeToggle"">启/停</button>
        <button type=""button"" class=""link-btn"" id=""btnChipCopyBridge"" hidden>复制</button>
      </span>
      <span class=""chip muted"" id=""chipClient"">
        <span class=""chip-dot""></span>
        <span id=""chipClientText"">Client: ...</span>
      </span>
      <span class=""chip muted"" id=""chipGuard"">
        <span class=""chip-dot""></span>
        <span id=""chipGuardText"">Kill Switch: ...</span>
      </span>
      <span class=""chip muted"" id=""chipCodex"">
        <span class=""chip-dot""></span>
        <span id=""chipCodexText"">Codex: ...</span>
        <button type=""button"" class=""link-btn"" id=""btnChipFixCodex"" hidden>修复</button>
      </span>
      <span class=""chip muted"" id=""chipLogin"">
        <span class=""chip-dot""></span>
        <span id=""chipLoginText"">登录窗口: 未开启</span>
        <button type=""button"" class=""link-btn"" id=""btnChipLoginAction"">开启 20s</button>
      </span>
    </div>

    <div class=""body"">
      <nav class=""toc"" id=""tocNav"">
        <a class=""active"" data-sec=""sec-proxy""><span data-i18n=""navProxy"">代理</span></a>
        <a data-sec=""sec-bridge""><span data-i18n=""navBridge"">桥接与防护</span></a>
        <a data-sec=""sec-launch""><span data-i18n=""navLaunch"">启动与快捷方式</span></a>
        <a data-sec=""sec-doctor""><span data-i18n=""navDoctor"">环境体检</span><span class=""toc-count"" id=""tocDoctorCount"" hidden>0</span></a>
        <a data-sec=""sec-logs""><span data-i18n=""navLogs"">实时日志</span><span class=""toc-count"" id=""tocLogsCount"">0</span></a>
      </nav>

      <main class=""content"" id=""mainContent"">
        <div id=""authErrorCard"" class=""section"" hidden>
          <div class=""doc-item fail"">
            <div class=""doc-head""><span class=""doc-badge"">403</span><span data-i18n=""authErrTitle"">缺少访问令牌</span></div>
            <div class=""doc-detail"" data-i18n=""authErrDesc"">请从系统托盘图标右键选择「打开控制台」重新启动本页面。</div>
          </div>
        </div>

        <section class=""section"" id=""sec-proxy"">
          <h2 class=""section-title"" data-i18n=""navProxy"">代理</h2>

          <div class=""setting"" data-field=""proxy.enabled"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblProxyEnabled"">启用上游代理</span>
              <code class=""setting-key"">proxy.enabled</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descProxyEnabled"">关闭后，如果开启了 Kill Switch，本地代理桥会阻断直连并返回 503 / 0x01。</div>
            <div class=""setting-control"">
              <label class=""check"">
                <input type=""checkbox"" id=""proxyEnabled"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkProxyEnabled"">启用通过上游代理转发</span>
              </label>
            </div>
          </div>

          <div class=""setting"" data-field=""proxy.type"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblProxyType"">代理协议</span>
              <code class=""setting-key"">proxy.type</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descProxyType"">选择上游代理客户端的协议类型；内置透明桥会统一为 ChatGPT 提供本地 HTTP/SOCKS5 入口。</div>
            <div class=""setting-control"">
              <div class=""segmented"" id=""proxyTypeSeg"" role=""radiogroup"">
                <button type=""button"" data-type=""socks5"" aria-checked=""false"">SOCKS5</button>
                <button type=""button"" data-type=""http"" aria-checked=""true"">HTTP</button>
                <button type=""button"" data-type=""direct"" aria-checked=""false"" data-i18n=""typeDirect"">直连</button>
              </div>
            </div>
          </div>

          <div class=""setting"" data-field=""proxy.host"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblProxyAddr"">地址与端口</span>
              <code class=""setting-key"">proxy.host / proxy.port</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descProxyAddr"">填写本机或局域网代理客户端的地址与端口，或点击常用端口胶囊快捷填充。</div>
            <div class=""setting-control"">
              <span class=""field-inline""><span data-i18n=""lblHost"">主机</span><input class=""input w-m"" type=""text"" id=""proxyHost"" placeholder=""127.0.0.1"" /></span>
              <span class=""field-inline""><span data-i18n=""lblPort"">端口</span><input class=""input w-s"" type=""number"" id=""proxyPort"" min=""1"" max=""65535"" /></span>
              <div class=""presets"" id=""portPresets"">
                <button type=""button"" class=""preset"" data-host=""127.0.0.1"" data-port=""7890"" data-type=""http"">7890 · Clash</button>
                <button type=""button"" class=""preset"" data-host=""127.0.0.1"" data-port=""7897"" data-type=""http"">7897 · Clash Verge</button>
                <button type=""button"" class=""preset"" data-host=""127.0.0.1"" data-port=""10808"" data-type=""socks5"">10808 · v2rayN</button>
                <button type=""button"" class=""preset"" data-host=""127.0.0.1"" data-port=""1080"" data-type=""socks5"">1080 · SOCKS</button>
              </div>
            </div>
          </div>

          <div class=""setting"" data-field=""proxy.auth"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblProxyAuth"">上游认证凭据（可选）</span>
              <code class=""setting-key"">proxy.username / proxy.password</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descProxyAuth"">支持 HTTP Basic 与 SOCKS5 RFC 1929 认证，密码在日志中自动脱敏。</div>
            <div class=""setting-control"">
              <input class=""input w-m"" type=""text"" id=""proxyUser"" autocomplete=""off"" placeholder=""Username"" />
              <div class=""secret-wrap"">
                <input class=""input w-m"" type=""password"" id=""proxyPass"" autocomplete=""new-password"" placeholder=""Password"" />
                <button type=""button"" class=""btn secondary"" id=""btnTogglePass"" data-i18n=""btnShow"">显示</button>
              </div>
            </div>
          </div>

          <div class=""setting"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblProbeTitle"">连通性测试与本机代理探测</span>
            </div>
            <div class=""setting-desc"" data-i18n=""descProbeTitle"">真实建立隧道至 chatgpt.com:443 并完成 TLS 握手校验，或一键扫描本机常见活跃端口。</div>
            <div class=""setting-control"">
              <button type=""button"" class=""btn secondary"" id=""btnTestConn"" data-i18n=""btnTestConn"">测试连接 (chatgpt.com:443)</button>
              <button type=""button"" class=""btn secondary"" id=""btnScanProxies"" data-i18n=""btnScanProxies"">扫描本机代理</button>
              <span class=""probe-result"" id=""probeResult""></span>
            </div>
            <div class=""scan-list"" id=""scanList""></div>
          </div>
        </section>

        <section class=""section"" id=""sec-bridge"">
          <h2 class=""section-title"" data-i18n=""navBridge"">桥接与防护</h2>

          <div class=""setting"" data-field=""bridge.enabled"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblBridgeEnabled"">内置本地透明代理桥</span>
              <code class=""setting-key"">bridge.enabled / listen_host / listen_port</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descBridgeEnabled"">单回环端口同时支持 HTTP CONNECT 与 SOCKS5 入站；解决 Chromium 不支持 SOCKS5 账号密码认证问题。</div>
            <div class=""setting-control"">
              <label class=""check"">
                <input type=""checkbox"" id=""bridgeEnabled"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkBridgeEnabled"">启用本地代理桥</span>
              </label>
              <span class=""field-inline""><span data-i18n=""lblListenHost"">监听</span><input class=""input w-m"" type=""text"" id=""bridgeHost"" /></span>
              <span class=""field-inline""><span data-i18n=""lblListenPort"">端口 (0=自动)</span><input class=""input w-s"" type=""number"" id=""bridgePort"" min=""0"" max=""65535"" /></span>
              <button type=""button"" class=""btn secondary"" id=""btnBridgeToggle"" data-i18n=""btnBridgeToggle"">启动 / 停止桥接</button>
            </div>
          </div>

          <div class=""setting"" data-field=""guard.kill_switch"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblKillSwitch"">Kill Switch 防直连熔断</span>
              <code class=""setting-key"">guard.kill_switch</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descKillSwitch"">上游代理关闭或断线时保持本地桥接监听并立即返回 HTTP 503 / SOCKS5 0x01，绝不允许回退直连。</div>
            <div class=""setting-control"">
              <label class=""check"">
                <input type=""checkbox"" id=""killSwitch"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkKillSwitch"">开启 Kill Switch 保护</span>
              </label>
              <button type=""button"" class=""btn secondary"" id=""btnToggleBreaker"" data-i18n=""btnToggleBreaker"">手动触发 / 解除熔断</button>
            </div>
          </div>

          <div class=""setting"" data-field=""guard.auto_fix_codex_toml"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblCodexToml"">Codex 重连修复 (~/.codex/config.toml)</span>
              <code class=""setting-key"">guard.auto_fix_codex_toml</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descCodexToml"">确保 config.toml 顶层存在 respect_system_proxy = true 且为 UTF-8 无 BOM 编码，解决「正在重新连接 1/5 → 5/5」。</div>
            <div class=""setting-control"">
              <label class=""check"">
                <input type=""checkbox"" id=""autoFixToml"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkAutoFixToml"">启动与体检时自动维护 config.toml</span>
              </label>
              <button type=""button"" class=""btn secondary"" id=""btnFixCodex"" data-i18n=""btnFixCodex"">立即修复 Codex 配置</button>
            </div>
          </div>
        </section>

        <section class=""section"" id=""sec-launch"">
          <h2 class=""section-title"" data-i18n=""navLaunch"">启动与快捷方式</h2>

          <div class=""setting"" data-field=""launch.target_mode"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblTargetMode"">客户端拉起方式</span>
              <code class=""setting-key"">launch.target_mode / custom_exe_path</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descTargetMode"">优先使用 Windows COM IApplicationActivationManager 激活 Store MSIX 包，自动适配更新版本号。</div>
            <div class=""setting-control"">
              <select class=""select"" id=""targetMode"">
                <option value=""auto"">auto (MSIX -&gt; Standalone)</option>
                <option value=""msix"">msix (OpenAI.Codex)</option>
                <option value=""standalone"">standalone (ChatGPT.exe)</option>
              </select>
              <input class=""input w-l"" type=""text"" id=""customExePath"" placeholder=""C:\Path\To\ChatGPT.exe (Optional)"" />
            </div>
          </div>

          <div class=""setting"" data-field=""launch.flags"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblLaunchFlags"">协议与环境变量注入</span>
              <code class=""setting-key"">launch.disable_quic / launch.inject_env</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descLaunchFlags"">禁用 QUIC 防止 UDP 绕过；写入用户级代理环境变量让 MSIX 内嵌 Codex/Node 后端走代理桥。</div>
            <div class=""setting-control"" style=""flex-direction:column; align-items:flex-start;"">
              <label class=""check"">
                <input type=""checkbox"" id=""disableQuic"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkDisableQuic"">传递 --disable-quic</span>
              </label>
              <label class=""check"">
                <input type=""checkbox"" id=""injectEnv"" />
                <span class=""box""><svg width=""12"" height=""12"" viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""2.4""><polyline points=""3 8 6.5 11.5 13 4.5""/></svg></span>
                <span data-i18n=""chkInjectEnv"">写入 HTTP_PROXY / HTTPS_PROXY / NODE_USE_ENV_PROXY=1</span>
              </label>
            </div>
          </div>

          <div class=""setting"" data-field=""launch.bypass_list"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblBypass"">绕过代理地址</span>
              <code class=""setting-key"">launch.bypass_list</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descBypass"">输入地址后按回车或逗号添加，映射为 --proxy-bypass-list 与 NO_PROXY。</div>
            <div class=""setting-control"">
              <div class=""tags"" id=""bypassTagsBox"">
                <input type=""text"" id=""bypassTagInput"" placeholder=""localhost, 127.0.0.1..."" />
              </div>
            </div>
          </div>

          <div class=""setting"" data-field=""launch.temp_sys_proxy_seconds"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblLoginWindow"">OAuth 浏览器登录临时系统代理</span>
              <code class=""setting-key"">launch.temp_sys_proxy_seconds</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descLoginWindow"">登录跳转到系统默认浏览器时提供临时系统代理窗口，到期由看门狗自动无损还原。</div>
            <div class=""setting-control"">
              <span class=""field-inline""><span data-i18n=""lblSeconds"">窗口秒数</span><input class=""input w-s"" type=""number"" id=""tempSysSec"" min=""5"" max=""3600"" /></span>
              <button type=""button"" class=""btn secondary"" id=""btnLoginWindow"" data-i18n=""btnLoginWindow"">开启临时登录系统代理</button>
              <button type=""button"" class=""btn secondary"" id=""btnLoginRestore"" data-i18n=""btnLoginRestore"">立即恢复系统代理</button>
            </div>
          </div>

          <div class=""setting"">
            <div class=""setting-head"">
              <span class=""setting-title"" data-i18n=""lblShortcutsOps"">快捷方式接管与系统还原</span>
              <code class=""setting-key"">guard.hijack_shortcuts</code>
            </div>
            <div class=""setting-desc"" data-i18n=""descShortcutsOps"">接管桌面与开始菜单 ChatGPT 快捷方式（自动保留原 .lnk 二进制备份），或一键完全还原。</div>
            <div class=""setting-control"">
              <button type=""button"" class=""btn secondary"" id=""btnTakeoverShortcuts"" data-i18n=""btnTakeoverShortcuts"">接管桌面快捷方式</button>
              <button type=""button"" class=""btn danger"" id=""btnRestoreAll"" data-i18n=""btnRestoreAll"">一键还原全部系统修改</button>
              <button type=""button"" class=""btn secondary"" id=""btnOpenConfigDir"" data-i18n=""btnOpenConfigDir"">打开配置目录</button>
              <button type=""button"" class=""btn secondary"" id=""btnOpenWizard"" data-i18n=""btnOpenWizard"">打开离线向导</button>
            </div>
          </div>
        </section>

        <section class=""section"" id=""sec-doctor"">
          <h2 class=""section-title"" data-i18n=""navDoctor"">环境体检</h2>
          <div class=""setting"">
            <div class=""setting-control"">
              <button type=""button"" class=""btn secondary"" id=""btnRunDoctor"" data-i18n=""btnRunDoctor"">运行全面体检 (8项)</button>
              <button type=""button"" class=""btn primary"" id=""btnDoctorFix"" data-i18n=""btnDoctorFix"">一键自动修复</button>
              <span class=""probe-result"" id=""doctorSummary""></span>
            </div>
            <div class=""doctor-list"" id=""doctorList""></div>
          </div>
        </section>

        <section class=""section"" id=""sec-logs"">
          <h2 class=""section-title"" data-i18n=""navLogs"">实时日志</h2>
          <div class=""setting"">
            <div class=""setting-control"">
              <button type=""button"" class=""btn secondary"" id=""btnRefreshLogs"" data-i18n=""btnRefreshLogs"">立即刷新</button>
              <button type=""button"" class=""btn secondary"" id=""btnPauseLogs"" data-i18n=""btnPauseLogs"">暂停自动刷新</button>
              <button type=""button"" class=""btn secondary"" id=""btnCopyLogs"" data-i18n=""btnCopyLogs"">复制脱敏日志</button>
              <button type=""button"" class=""btn secondary"" id=""btnOpenLogDir"" data-i18n=""btnOpenLogDir"">打开日志目录</button>
            </div>

            <div class=""log-box"">
              <div class=""tunnel-table-wrap"">
                <table class=""tunnel-table"">
                  <thead>
                    <tr>
                      <th data-i18n=""colTime"">时间</th>
                      <th data-i18n=""colProto"">协议</th>
                      <th data-i18n=""colTarget"">目标</th>
                      <th data-i18n=""colStatus"">状态</th>
                      <th data-i18n=""colLatency"">延迟</th>
                      <th data-i18n=""colDetail"">详情</th>
                    </tr>
                  </thead>
                  <tbody id=""tunnelBody""></tbody>
                </table>
              </div>
            </div>

            <div class=""log-box"">
              <pre class=""term"" id=""appLogsPre""></pre>
            </div>
          </div>
        </section>
      </main>

      <aside class=""drawer"" id=""jsonDrawer"" hidden>
        <div class=""drawer-head"">
          <span>config.json</span>
          <div style=""display:flex; gap:6px;"">
            <button type=""button"" class=""btn secondary"" id=""btnCopyJson"" data-i18n=""btnCopy"">复制</button>
            <button type=""button"" class=""icon-btn"" id=""btnCloseDrawer"">✕</button>
          </div>
        </div>
        <pre class=""code"" id=""jsonPreviewCode""></pre>
      </aside>
    </div>
  </div>

  <div class=""agp-confirm"" id=""confirmModal"" hidden>
    <div class=""agp-confirm-box"">
      <h2 id=""confirmTitle"">Confirm</h2>
      <p id=""confirmMessage""></p>
      <div class=""agp-confirm-actions"">
        <button type=""button"" class=""btn secondary"" id=""confirmCancel"" data-i18n=""btnCancel"">取消</button>
        <button type=""button"" class=""btn primary"" id=""confirmOk"" data-i18n=""btnConfirm"">确认</button>
      </div>
    </div>
  </div>

  <div class=""toasts"" id=""toastBox""></div>

  <script>
    (function () {
      ""use strict"";

      var urlParams = new URLSearchParams(window.location.search || """");
      var authToken = urlParams.get(""token"") || """";
      try {
        if (authToken) sessionStorage.setItem(""cgp_token"", authToken);
        else authToken = sessionStorage.getItem(""cgp_token"") || """";
      } catch (e) {}
      if (urlParams.has(""token"") && window.history && window.history.replaceState) {
        window.history.replaceState(null, """", window.location.pathname || ""/"");
      }

      var I18N = {
        ""zh-cn"": {
          unsaved: ""未保存"",
          btnResetDefaults: ""默认"",
          btnRestoreShort: ""还原"",
          btnSave: ""保存"",
          btnLaunchMain: ""启动代理并运行 ChatGPT"",
          killBannerTitle: ""Kill Switch 熔断保护生效中："",
          btnResetBreaker: ""解除熔断"",
          navProxy: ""代理"",
          navBridge: ""桥接与防护"",
          navLaunch: ""启动与快捷方式"",
          navDoctor: ""环境体检"",
          navLogs: ""实时日志"",
          authErrTitle: ""缺少访问令牌"",
          authErrDesc: ""请从系统托盘图标右键选择「打开控制台」重新启动本页面。"",
          lblProxyEnabled: ""启用上游代理"",
          descProxyEnabled: ""关闭后，如果开启了 Kill Switch，本地代理桥会阻断直连并返回 503 / 0x01。"",
          chkProxyEnabled: ""启用通过上游代理转发"",
          lblProxyType: ""代理协议"",
          descProxyType: ""选择上游代理客户端的协议类型；内置透明桥会统一为 ChatGPT 提供本地 HTTP/SOCKS5 入口。"",
          typeDirect: ""直连"",
          lblProxyAddr: ""地址与端口"",
          descProxyAddr: ""填写本机或局域网代理客户端的地址与端口，或点击常用端口胶囊快捷填充。"",
          lblHost: ""主机"",
          lblPort: ""端口"",
          lblProxyAuth: ""上游认证凭据（可选）"",
          descProxyAuth: ""支持 HTTP Basic 与 SOCKS5 RFC 1929 认证，密码在日志中自动脱敏。"",
          btnShow: ""显示"",
          btnHide: ""隐藏"",
          lblProbeTitle: ""连通性测试与本机代理探测"",
          descProbeTitle: ""真实建立隧道至 chatgpt.com:443 并完成 TLS 握手校验，或一键扫描本机常见活跃端口。"",
          btnTestConn: ""测试连接 (chatgpt.com:443)"",
          btnTesting: ""正在测试 TLS..."",
          btnScanProxies: ""扫描本机代理"",
          btnScanning: ""正在扫描..."",
          lblBridgeEnabled: ""内置本地透明代理桥"",
          descBridgeEnabled: ""单回环端口同时支持 HTTP CONNECT 与 SOCKS5 入站；解决 Chromium 不支持 SOCKS5 账号密码认证问题。"",
          chkBridgeEnabled: ""启用本地代理桥"",
          lblListenHost: ""监听"",
          lblListenPort: ""端口 (0=自动)"",
          btnBridgeToggle: ""启动 / 停止桥接"",
          lblKillSwitch: ""Kill Switch 防直连熔断"",
          descKillSwitch: ""上游代理关闭或断线时保持本地桥接监听并立即返回 HTTP 503 / SOCKS5 0x01，绝不允许回退直连。"",
          chkKillSwitch: ""开启 Kill Switch 保护"",
          btnToggleBreaker: ""手动触发 / 解除熔断"",
          lblCodexToml: ""Codex 重连修复 (~/.codex/config.toml)"",
          descCodexToml: ""确保 config.toml 顶层存在 respect_system_proxy = true 且为 UTF-8 无 BOM 编码，解决「正在重新连接 1/5 → 5/5」。"",
          chkAutoFixToml: ""启动与体检时自动维护 config.toml"",
          btnFixCodex: ""立即修复 Codex 配置"",
          lblTargetMode: ""客户端拉起方式"",
          descTargetMode: ""优先使用 Windows COM IApplicationActivationManager 激活 Store MSIX 包，自动适配更新版本号。"",
          lblLaunchFlags: ""协议与环境变量注入"",
          descLaunchFlags: ""禁用 QUIC 防止 UDP 绕过；写入用户级代理环境变量让 MSIX 内嵌 Codex/Node 后端走代理桥。"",
          chkDisableQuic: ""传递 --disable-quic"",
          chkInjectEnv: ""写入 HTTP_PROXY / HTTPS_PROXY / NODE_USE_ENV_PROXY=1"",
          lblBypass: ""绕过代理地址"",
          descBypass: ""输入地址后按回车或逗号添加，映射为 --proxy-bypass-list 与 NO_PROXY。"",
          lblLoginWindow: ""OAuth 浏览器登录临时系统代理"",
          descLoginWindow: ""登录跳转到系统默认浏览器时提供临时系统代理窗口，到期由看门狗自动无损还原。"",
          lblSeconds: ""窗口秒数"",
          btnLoginWindow: ""开启临时登录系统代理"",
          btnLoginRestore: ""立即恢复系统代理"",
          lblShortcutsOps: ""快捷方式接管与系统还原"",
          descShortcutsOps: ""接管桌面与开始菜单 ChatGPT 快捷方式（自动保留原 .lnk 二进制备份），或一键完全还原。"",
          btnTakeoverShortcuts: ""接管桌面快捷方式"",
          btnRestoreAll: ""一键还原全部系统修改"",
          btnOpenConfigDir: ""打开配置目录"",
          btnOpenWizard: ""打开离线向导"",
          btnRunDoctor: ""运行全面体检 (8项)"",
          btnDoctorFix: ""一键自动修复"",
          btnRefreshLogs: ""立即刷新"",
          btnPauseLogs: ""暂停自动刷新"",
          btnResumeLogs: ""恢复自动刷新"",
          btnCopyLogs: ""复制脱敏日志"",
          btnOpenLogDir: ""打开日志目录"",
          colTime: ""时间"",
          colProto: ""协议"",
          colTarget: ""目标"",
          colStatus: ""状态"",
          colLatency: ""延迟"",
          colDetail: ""详情"",
          btnCopy: ""复制"",
          btnCancel: ""取消"",
          btnConfirm: ""确认"",
          confirmRestoreTitle: ""一键还原确认"",
          confirmRestoreBody: ""确认还原临时系统代理、恢复桌面/开始菜单原始快捷方式并清理用户代理环境变量？"",
          confirmResetTitle: ""恢复默认配置"",
          confirmResetBody: ""确认将所有代理、桥接与启动参数恢复为默认配置并保存？"",
          toastSaved: ""配置已保存并热更新至代理桥"",
          toastCopied: ""已复制到剪贴板"",
          toastNoScan: ""未探测到常见本地代理端口，请先开启代理客户端。"",
          clickFill: ""填入""
        },
        ""en"": {
          unsaved: ""Unsaved"",
          btnResetDefaults: ""Reset"",
          btnRestoreShort: ""Restore"",
          btnSave: ""Save"",
          btnLaunchMain: ""Start Proxy & Launch ChatGPT"",
          killBannerTitle: ""Kill Switch Circuit Breaker Active:"",
          btnResetBreaker: ""Reset Breaker"",
          navProxy: ""Proxy"",
          navBridge: ""Bridge & Guard"",
          navLaunch: ""Launch & Shortcuts"",
          navDoctor: ""Diagnostics"",
          navLogs: ""Live Logs"",
          authErrTitle: ""Missing Access Token"",
          authErrDesc: ""Please re-open this console from the system tray menu."",
          lblProxyEnabled: ""Enable Upstream Proxy"",
          descProxyEnabled: ""When disabled with Kill Switch enabled, local bridge returns 503 / 0x01 and blocks direct traffic."",
          chkProxyEnabled: ""Forward traffic via upstream proxy"",
          lblProxyType: ""Proxy Protocol"",
          descProxyType: ""Protocol of your upstream proxy client; built-in bridge exposes a unified local endpoint for ChatGPT."",
          typeDirect: ""Direct"",
          lblProxyAddr: ""Host & Port"",
          descProxyAddr: ""Enter proxy address and port, or click a common preset pill below."",
          lblHost: ""Host"",
          lblPort: ""Port"",
          lblProxyAuth: ""Upstream Credentials (Optional)"",
          descProxyAuth: ""Supports HTTP Basic and SOCKS5 RFC 1929 auth; passwords are redacted in logs."",
          btnShow: ""Show"",
          btnHide: ""Hide"",
          lblProbeTitle: ""Connectivity Probe & Local Port Scan"",
          descProbeTitle: ""Establishes a real tunnel to chatgpt.com:443 with TLS verification, or scans active local proxy ports."",
          btnTestConn: ""Test Connection (chatgpt.com:443)"",
          btnTesting: ""Testing TLS..."",
          btnScanProxies: ""Scan Local Proxies"",
          btnScanning: ""Scanning..."",
          lblBridgeEnabled: ""Built-in Local Transparent Bridge"",
          descBridgeEnabled: ""Accepts HTTP CONNECT and SOCKS5 on one loopback port; enables authenticated SOCKS5 for Chromium."",
          chkBridgeEnabled: ""Enable local proxy bridge"",
          lblListenHost: ""Listen"",
          lblListenPort: ""Port (0=auto)"",
          btnBridgeToggle: ""Start / Stop Bridge"",
          lblKillSwitch: ""Kill Switch Protection"",
          descKillSwitch: ""Keeps bridge listening and responds HTTP 503 / SOCKS5 0x01 when upstream is disabled or unreachable."",
          chkKillSwitch: ""Enable Kill Switch"",
          btnToggleBreaker: ""Trip / Reset Breaker"",
          lblCodexToml: ""Codex Reconnect Fix (~/.codex/config.toml)"",
          descCodexToml: ""Ensures top-level respect_system_proxy = true in UTF-8 without BOM to fix 1/5 -> 5/5 reconnect loops."",
          chkAutoFixToml: ""Auto-maintain config.toml on launch & repair"",
          btnFixCodex: ""Fix Codex Config Now"",
          lblTargetMode: ""Client Launch Target"",
          descTargetMode: ""Prefers Windows COM IApplicationActivationManager for Store MSIX packages."",
          lblLaunchFlags: ""Protocol & Environment Injection"",
          descLaunchFlags: ""Pass --disable-quic and inject user proxy env vars for MSIX Codex/Node backends."",
          chkDisableQuic: ""Pass --disable-quic"",
          chkInjectEnv: ""Inject HTTP_PROXY / HTTPS_PROXY / NODE_USE_ENV_PROXY=1"",
          lblBypass: ""Bypass List"",
          descBypass: ""Press Enter or comma to add entries mapped to --proxy-bypass-list and NO_PROXY."",
          lblLoginWindow: ""OAuth Login Temporary System Proxy"",
          descLoginWindow: ""Temporarily applies Windows system proxy for browser OAuth login with automatic watchdog restore."",
          lblSeconds: ""Seconds"",
          btnLoginWindow: ""Enable Login SysProxy"",
          btnLoginRestore: ""Restore SysProxy Now"",
          lblShortcutsOps: ""Shortcuts & System Restore"",
          descShortcutsOps: ""Back up and take over ChatGPT shortcuts, or restore all system modifications cleanly."",
          btnTakeoverShortcuts: ""Take Over Shortcuts"",
          btnRestoreAll: ""Restore All System Changes"",
          btnOpenConfigDir: ""Open Config Folder"",
          btnOpenWizard: ""Open Offline Wizard"",
          btnRunDoctor: ""Run Diagnostics (8)"",
          btnDoctorFix: ""Auto-Fix Issues"",
          btnRefreshLogs: ""Refresh"",
          btnPauseLogs: ""Pause Auto-Refresh"",
          btnResumeLogs: ""Resume Auto-Refresh"",
          btnCopyLogs: ""Copy Redacted Logs"",
          btnOpenLogDir: ""Open Logs Folder"",
          colTime: ""Time"",
          colProto: ""Protocol"",
          colTarget: ""Target"",
          colStatus: ""Status"",
          colLatency: ""Latency"",
          colDetail: ""Detail"",
          btnCopy: ""Copy"",
          btnCancel: ""Cancel"",
          btnConfirm: ""Confirm"",
          confirmRestoreTitle: ""Confirm System Restore"",
          confirmRestoreBody: ""Restore temporary system proxy, original desktop/start-menu shortcuts, and clear user proxy env vars?"",
          confirmResetTitle: ""Reset to Defaults"",
          confirmResetBody: ""Reset all proxy, bridge, and launch settings to defaults and save?"",
          toastSaved: ""Configuration saved and applied to bridge"",
          toastCopied: ""Copied to clipboard"",
          toastNoScan: ""No active local proxy found on common ports."",
          clickFill: ""Use""
        }
      };

      var appState = null;
      var formConfig = null;
      var savedJsonSnapshot = """";
      var currentLang = ""zh-cn"";
      var logsPaused = false;
      var scannedProxies = [];

      function $(id) { return document.getElementById(id); }

      function escapeHtml(str) {
        return String(str === null || str === undefined ? """" : str)
          .replace(/&/g, ""&amp;"")
          .replace(/</g, ""&lt;"")
          .replace(/>/g, ""&gt;"")
          .replace(/\""/g, ""&quot;"")
          .replace(/'/g, ""&#39;"");
      }

      function t(key) {
        var dict = I18N[currentLang] || I18N[""zh-cn""];
        return dict[key] || key;
      }

      function resolveLang(langCfg) {
        if (langCfg === ""zh-cn"" || langCfg === ""en"") return langCfg;
        return (navigator.language || ""zh"").toLowerCase().indexOf(""zh"") === 0 ? ""zh-cn"" : ""en"";
      }

      function resolveTheme(themeCfg, sysDark) {
        if (themeCfg === ""light"" || themeCfg === ""dark"") return themeCfg;
        if (window.matchMedia && window.matchMedia(""(prefers-color-scheme: dark)"").matches) return ""dark"";
        return sysDark === false ? ""light"" : ""dark"";
      }

      function applyThemeAndLang(cfg, sysDark) {
        currentLang = resolveLang(cfg.language);
        var resolvedTheme = resolveTheme(cfg.theme, sysDark);
        document.documentElement.setAttribute(""data-theme"", resolvedTheme);
        document.documentElement.lang = currentLang === ""en"" ? ""en"" : ""zh-CN"";

        var nodes = document.querySelectorAll(""[data-i18n]"");
        for (var i = 0; i < nodes.length; i++) {
          var key = nodes[i].getAttribute(""data-i18n"");
          if (key === ""btnPauseLogs"" && logsPaused) {
            nodes[i].textContent = t(""btnResumeLogs"");
          } else {
            nodes[i].textContent = t(key);
          }
        }
        $(""uiLangSelect"").value = cfg.language || ""auto"";
        $(""uiThemeSelect"").value = cfg.theme || ""system"";
      }

      function showToast(msg, kind) {
        var box = $(""toastBox"");
        var el = document.createElement(""div"");
        el.className = ""toast "" + (kind || """");
        el.textContent = String(msg || """");
        box.appendChild(el);
        setTimeout(function () {
          if (el.parentNode) el.parentNode.removeChild(el);
        }, 3000);
      }

      function askConfirm(title, message, onYes) {
        $(""confirmTitle"").textContent = title;
        $(""confirmMessage"").textContent = message;
        $(""confirmModal"").hidden = false;
        $(""confirmOk"").onclick = function () {
          $(""confirmModal"").hidden = true;
          onYes();
        };
      }
      $(""confirmCancel"").onclick = function () { $(""confirmModal"").hidden = true; };

      function apiCall(method, path, bodyObj) {
        var opts = {
          method: method,
          headers: {
            ""X-CGP-Token"": authToken
          }
        };
        if (bodyObj !== undefined && bodyObj !== null) {
          opts.headers[""Content-Type""] = ""application/json; charset=utf-8"";
          opts.body = JSON.stringify(bodyObj);
        }
        return fetch(path, opts).then(function (resp) {
          return resp.text().then(function (txt) {
            var data = {};
            try { data = txt ? JSON.parse(txt) : {}; } catch (e) { data = { ok: false, error: txt }; }
            if (!resp.ok) {
              throw new Error(data.error || (""HTTP "" + resp.status));
            }
            return data;
          });
        });
      }

      function cloneObj(o) { return JSON.parse(JSON.stringify(o)); }

      function readFormIntoConfig() {
        var c = cloneObj(formConfig);
        c.language = $(""uiLangSelect"").value || ""auto"";
        c.theme = $(""uiThemeSelect"").value || ""system"";
        c.proxy.enabled = $(""proxyEnabled"").checked;
        c.proxy.host = ($(""proxyHost"").value || ""127.0.0.1"").trim() || ""127.0.0.1"";
        var pPort = parseInt($(""proxyPort"").value, 10);
        c.proxy.port = (isNaN(pPort) || pPort < 1 || pPort > 65535) ? 7897 : pPort;
        c.proxy.username = $(""proxyUser"").value || """";
        c.proxy.password = $(""proxyPass"").value || """";

        c.bridge.enabled = $(""bridgeEnabled"").checked;
        c.bridge.listen_host = ($(""bridgeHost"").value || ""127.0.0.1"").trim() || ""127.0.0.1"";
        var bPort = parseInt($(""bridgePort"").value, 10);
        c.bridge.listen_port = (isNaN(bPort) || bPort < 0 || bPort > 65535) ? 0 : bPort;

        c.guard.kill_switch = $(""killSwitch"").checked;
        c.guard.auto_fix_codex_toml = $(""autoFixToml"").checked;

        c.launch.target_mode = $(""targetMode"").value || ""auto"";
        c.launch.custom_exe_path = ($(""customExePath"").value || """").trim();
        c.launch.disable_quic = $(""disableQuic"").checked;
        c.launch.inject_env = $(""injectEnv"").checked;
        var lwSec = parseInt($(""tempSysSec"").value, 10);
        c.launch.temp_sys_proxy_seconds = (isNaN(lwSec) || lwSec < 5 || lwSec > 3600) ? 20 : lwSec;
        return c;
      }

      function populateForm(cfg) {
        formConfig = cloneObj(cfg);
        $(""proxyEnabled"").checked = !!cfg.proxy.enabled;
        $(""proxyHost"").value = cfg.proxy.host || ""127.0.0.1"";
        $(""proxyPort"").value = cfg.proxy.port || 7897;
        $(""proxyUser"").value = cfg.proxy.username || """";
        $(""proxyPass"").value = cfg.proxy.password || """";
        updateTypeSegmented(cfg.proxy.type || ""http"");
        updatePresetHighlight();

        $(""bridgeEnabled"").checked = !!cfg.bridge.enabled;
        $(""bridgeHost"").value = cfg.bridge.listen_host || ""127.0.0.1"";
        $(""bridgePort"").value = cfg.bridge.listen_port || 0;

        $(""killSwitch"").checked = !!cfg.guard.kill_switch;
        $(""autoFixToml"").checked = !!cfg.guard.auto_fix_codex_toml;

        $(""targetMode"").value = cfg.launch.target_mode || ""auto"";
        $(""customExePath"").value = cfg.launch.custom_exe_path || """";
        $(""disableQuic"").checked = !!cfg.launch.disable_quic;
        $(""injectEnv"").checked = !!cfg.launch.inject_env;
        $(""tempSysSec"").value = cfg.launch.temp_sys_proxy_seconds || 20;
        renderBypassTags(cfg.launch.bypass_list || []);
        updateDirtyAndPreview();
      }

      function updateTypeSegmented(typeVal) {
        formConfig.proxy.type = typeVal;
        var btns = $(""proxyTypeSeg"").querySelectorAll(""button"");
        for (var i = 0; i < btns.length; i++) {
          btns[i].setAttribute(""aria-checked"", btns[i].getAttribute(""data-type"") === typeVal ? ""true"" : ""false"");
        }
      }

      function updatePresetHighlight() {
        var h = ($(""proxyHost"").value || """").trim();
        var p = String($(""proxyPort"").value || """");
        var tVal = formConfig ? formConfig.proxy.type : """";
        var btns = $(""portPresets"").querySelectorAll(""button"");
        for (var i = 0; i < btns.length; i++) {
          var match = btns[i].getAttribute(""data-host"") === h &&
                      btns[i].getAttribute(""data-port"") === p &&
                      btns[i].getAttribute(""data-type"") === tVal;
          btns[i].setAttribute(""aria-pressed"", match ? ""true"" : ""false"");
        }
      }

      function renderBypassTags(list) {
        var box = $(""bypassTagsBox"");
        var input = $(""bypassTagInput"");
        while (box.firstChild && box.firstChild !== input) {
          box.removeChild(box.firstChild);
        }
        for (var i = 0; i < list.length; i++) {
          (function (idx, text) {
            var span = document.createElement(""span"");
            span.className = ""tag"";
            var label = document.createElement(""span"");
            label.textContent = text;
            var rm = document.createElement(""button"");
            rm.type = ""button"";
            rm.textContent = ""×"";
            rm.onclick = function () {
              formConfig.launch.bypass_list.splice(idx, 1);
              renderBypassTags(formConfig.launch.bypass_list);
              updateDirtyAndPreview();
            };
            span.appendChild(label);
            span.appendChild(rm);
            box.insertBefore(span, input);
          })(i, list[i]);
        }
      }

      function updateDirtyAndPreview() {
        if (!formConfig) return;
        var current = readFormIntoConfig();
        var pretty = JSON.stringify(current, null, 2);
        $(""jsonPreviewCode"").textContent = pretty + ""\n"";
        var isDirty = savedJsonSnapshot !== """" && pretty !== savedJsonSnapshot;
        $(""dirtyBadge"").hidden = !isDirty;
        $(""btnTopSave"").disabled = !isDirty;
        updatePresetHighlight();
      }

      function formatBytes(n) {
        if (!n || n < 1024) return (n || 0) + "" B"";
        if (n < 1048576) return (n / 1024).toFixed(1) + "" KB"";
        return (n / 1048576).toFixed(2) + "" MB"";
      }

      function renderStatusChips(st) {
        appState = st;
        $(""configPathLabel"").textContent = (st.paths && st.paths.configPath) ? st.paths.configPath : ""config.json"";

        var b = st.bridge || {};
        var chipB = $(""chipBridge"");
        chipB.className = ""chip "" + (b.IsCircuitBroken ? ""err"" : (b.IsRunning ? ""ok"" : ""muted""));
        $(""chipBridgeText"").textContent = b.IsRunning
          ? (""Bridge :"" + b.ListenPort + "" ("" + formatBytes(b.BytesSent) + "" / "" + formatBytes(b.BytesReceived) + "")"")
          : ""Bridge: Stopped"";
        $(""btnChipCopyBridge"").hidden = !b.IsRunning;

        var c = st.chatGpt || {};
        var chipC = $(""chipClient"");
        chipC.className = ""chip "" + (c.IsInstalled ? ""ok"" : ""warn"");
        $(""chipClientText"").textContent = c.IsInstalled
          ? (""ChatGPT: "" + c.InstallType.toUpperCase() + (c.Version ? ("" "" + c.Version) : """") + (c.IsRunning ? "" [Running]"" : """"))
          : ""ChatGPT: Not Installed"";

        var ks = st.config && st.config.guard && st.config.guard.kill_switch;
        var chipG = $(""chipGuard"");
        chipG.className = ""chip "" + (b.IsCircuitBroken ? ""err"" : (ks ? ""ok"" : ""muted""));
        $(""chipGuardText"").textContent = b.IsCircuitBroken
          ? (""Kill Switch: BROKEN ("" + (b.BlockedByKillSwitch || 0) + "")"")
          : (ks ? ""Kill Switch: Armed"" : ""Kill Switch: Off"");

        $(""killBanner"").hidden = !b.IsCircuitBroken;
        $(""killBannerReason"").textContent = b.CircuitBreakReason || """";

        var cx = st.codexConfig || {};
        var chipCx = $(""chipCodex"");
        var cxOk = cx.WasCompliant || cx.Fixed;
        chipCx.className = ""chip "" + (cxOk ? ""ok"" : ""warn"");
        $(""chipCodexText"").textContent = cxOk ? ""Codex TOML: OK"" : ""Codex TOML: Needs Fix"";
        $(""btnChipFixCodex"").hidden = cxOk;

        var lw = st.loginWindow || {};
        var chipLw = $(""chipLogin"");
        chipLw.className = ""chip "" + (lw.active ? ""warn"" : ""muted"");
        $(""chipLoginText"").textContent = lw.active
          ? (""Login SysProxy: "" + (lw.remainingSeconds || 0) + ""s"")
          : ""Login SysProxy: Off"";
        $(""btnChipLoginAction"").textContent = lw.active ? t(""btnLoginRestore"") : (""20s"");

        if (st.lastDoctor) {
          renderDoctorReport(st.lastDoctor);
        }
      }

      function renderDoctorReport(report) {
        if (!report || !report.Checks) return;
        var summaryEl = $(""doctorSummary"");
        summaryEl.className = ""probe-result "" + (report.OverallStatus === ""ok"" ? ""ok"" : (report.OverallStatus === ""fail"" ? ""fail"" : """"));
        summaryEl.textContent = ""Overall: "" + String(report.OverallStatus || """").toUpperCase();

        var failOrWarn = 0;
        var html = [];
        for (var i = 0; i < report.Checks.length; i++) {
          var item = report.Checks[i];
          var cls = (item.Status === ""ok"" || item.Status === ""warn"" || item.Status === ""fail"") ? item.Status : ""info"";
          if (cls === ""warn"" || cls === ""fail"") failOrWarn++;
          html.push(
            '<div class=""doc-item ' + cls + '"">' +
              '<div class=""doc-head""><span class=""doc-badge"">' + escapeHtml(cls) + '</span><span>' + escapeHtml(item.Name) + '</span></div>' +
              '<div class=""doc-detail"">' + escapeHtml(item.Detail) + '</div>' +
              (item.Suggestion ? ('<div class=""doc-sug"">' + escapeHtml(item.Suggestion) + '</div>') : """") +
            '</div>'
          );
        }
        $(""doctorList"").innerHTML = html.join("""");

        var badge = $(""tocDoctorCount"");
        badge.textContent = String(failOrWarn);
        badge.hidden = failOrWarn === 0;
        badge.className = ""toc-count"" + (report.OverallStatus === ""fail"" ? "" err"" : """");
      }

      function renderScanResults(proxies) {
        scannedProxies = proxies || [];
        var listEl = $(""scanList"");
        if (scannedProxies.length === 0) {
          listEl.innerHTML = '<span class=""muted"">' + escapeHtml(t(""toastNoScan"")) + '</span>';
          return;
        }
        var curHost = ($(""proxyHost"").value || """").trim();
        var curPort = parseInt($(""proxyPort"").value, 10);
        var html = [];
        for (var i = 0; i < scannedProxies.length; i++) {
          var p = scannedProxies[i];
          var isCur = p.Host === curHost && p.Port === curPort;
          var label = p.Host + "":"" + p.Port;
          var proc = p.ProcessName ? p.ProcessName : (p.Pid > 0 ? (""PID "" + p.Pid) : """");
          html.push(
            '<button type=""button"" class=""scan-chip' + (isCur ? "" current"" : """") + '"" data-idx=""' + i + '"">' +
              '<span class=""scan-type"">' + escapeHtml(p.ProtocolGuess) + '</span>' +
              '<span>' + escapeHtml(label) + '</span>' +
              (proc ? ('<span class=""muted"">' + escapeHtml(proc) + '</span>') : """") +
              '<span class=""scan-action"">' + escapeHtml(t(""clickFill"")) + '</span>' +
            '</button>'
          );
        }
        listEl.innerHTML = html.join("""");
        var btns = listEl.querySelectorAll("".scan-chip"");
        for (var j = 0; j < btns.length; j++) {
          btns[j].onclick = function () {
            var idx = parseInt(this.getAttribute(""data-idx""), 10);
            var picked = scannedProxies[idx];
            if (!picked) return;
            $(""proxyEnabled"").checked = true;
            $(""proxyHost"").value = picked.Host || ""127.0.0.1"";
            $(""proxyPort"").value = picked.Port;
            updateTypeSegmented(picked.ProtocolGuess === ""socks5"" ? ""socks5"" : ""http"");
            updateDirtyAndPreview();
            $(""btnTopSave"").classList.add(""attention"");
            setTimeout(function () { $(""btnTopSave"").classList.remove(""attention""); }, 4800);
          };
        }
      }

      function refreshLogs() {
        if (!authToken || logsPaused) return;
        apiCall(""GET"", ""/api/logs"").then(function (data) {
          var tunnels = data.tunnels || [];
          $(""tocLogsCount"").textContent = String(tunnels.length);
          var rows = [];
          for (var i = tunnels.length - 1; i >= 0; i--) {
            var tItem = tunnels[i];
            var stCls = (tItem.Status === ""FAILED"" || tItem.Status === ""KILL_SWITCH_BLOCKED"")
              ? ""st-err"" : (tItem.Status === ""CONNECTED"" ? ""st-ok"" : ""st-muted"");
            var timeStr = String(tItem.Timestamp || """").replace(/^.*T/, """").replace(/\..*$/, """");
            rows.push(
              '<tr>' +
                '<td>' + escapeHtml(timeStr) + '</td>' +
                '<td>' + escapeHtml(tItem.ClientProtocol) + '</td>' +
                '<td class=""wrap"">' + escapeHtml(tItem.TargetHost + "":"" + tItem.TargetPort) + '</td>' +
                '<td class=""' + stCls + '"">' + escapeHtml(tItem.Status) + '</td>' +
                '<td>' + escapeHtml(tItem.LatencyMs > 0 ? (tItem.LatencyMs + ""ms"") : ""-"") + '</td>' +
                '<td class=""wrap"">' + escapeHtml(tItem.Error || """") + '</td>' +
              '</tr>'
            );
          }
          $(""tunnelBody"").innerHTML = rows.join("""");

          var logs = data.appLogs || [];
          var pre = $(""appLogsPre"");
          var atBottom = (pre.scrollHeight - pre.scrollTop - pre.clientHeight) < 28;
          pre.textContent = logs.join(""\n"");
          if (atBottom) pre.scrollTop = pre.scrollHeight;
        }).catch(function () { });
      }

      function loadInitialState() {
        if (!authToken) {
          $(""authErrorCard"").hidden = false;
          return;
        }
        apiCall(""GET"", ""/api/state"").then(function (st) {
          savedJsonSnapshot = JSON.stringify(st.config, null, 2);
          applyThemeAndLang(st.config, st.systemDark);
          populateForm(st.config);
          renderStatusChips(st);
          refreshLogs();
        }).catch(function (err) {
          showToast(err.message, ""err"");
        });
      }

      function saveCurrentConfig() {
        var payload = readFormIntoConfig();
        return apiCall(""POST"", ""/api/save"", payload).then(function (st) {
          savedJsonSnapshot = JSON.stringify(st.config, null, 2);
          applyThemeAndLang(st.config, st.systemDark);
          populateForm(st.config);
          renderStatusChips(st);
          showToast(t(""toastSaved""), ""ok"");
          return st;
        }).catch(function (err) {
          showToast(err.message, ""err"");
        });
      }

      // Navigation TOC
      var tocLinks = $(""tocNav"").querySelectorAll(""a[data-sec]"");
      for (var n = 0; n < tocLinks.length; n++) {
        tocLinks[n].onclick = function () {
          for (var m = 0; m < tocLinks.length; m++) tocLinks[m].classList.remove(""active"");
          this.classList.add(""active"");
          var sec = $(this.getAttribute(""data-sec""));
          if (sec) sec.scrollIntoView({ behavior: ""smooth"", block: ""start"" });
        };
      }

      // Segmented type
      var segBtns = $(""proxyTypeSeg"").querySelectorAll(""button"");
      for (var s = 0; s < segBtns.length; s++) {
        segBtns[s].onclick = function () {
          updateTypeSegmented(this.getAttribute(""data-type""));
          updateDirtyAndPreview();
        };
      }

      // Presets
      var presetBtns = $(""portPresets"").querySelectorAll(""button"");
      for (var p = 0; p < presetBtns.length; p++) {
        presetBtns[p].onclick = function () {
          $(""proxyEnabled"").checked = true;
          $(""proxyHost"").value = this.getAttribute(""data-host"");
          $(""proxyPort"").value = this.getAttribute(""data-port"");
          updateTypeSegmented(this.getAttribute(""data-type""));
          updateDirtyAndPreview();
        };
      }

      // Bypass tags
      function commitBypassTag() {
        var inp = $(""bypassTagInput"");
        var parts = (inp.value || """").split(/[,;\n]+/);
        var added = false;
        for (var i = 0; i < parts.length; i++) {
          var v = parts[i].trim();
          if (v && formConfig.launch.bypass_list.indexOf(v) === -1) {
            formConfig.launch.bypass_list.push(v);
            added = true;
          }
        }
        inp.value = """";
        if (added) {
          renderBypassTags(formConfig.launch.bypass_list);
          updateDirtyAndPreview();
        }
      }
      $(""bypassTagInput"").addEventListener(""keydown"", function (e) {
        if (e.key === ""Enter"" || e.key === "","") {
          e.preventDefault();
          commitBypassTag();
        }
      });
      $(""bypassTagInput"").addEventListener(""blur"", commitBypassTag);

      // Watch form edits
      var allInputs = document.querySelectorAll(""#mainContent input, #mainContent select"");
      for (var k = 0; k < allInputs.length; k++) {
        if (allInputs[k].id === ""bypassTagInput"") continue;
        allInputs[k].addEventListener(""input"", updateDirtyAndPreview);
        allInputs[k].addEventListener(""change"", updateDirtyAndPreview);
      }

      $(""uiLangSelect"").onchange = function () {
        if (!formConfig) return;
        formConfig.language = this.value;
        applyThemeAndLang(readFormIntoConfig(), appState ? appState.systemDark : true);
        updateDirtyAndPreview();
      };
      $(""uiThemeSelect"").onchange = function () {
        if (!formConfig) return;
        formConfig.theme = this.value;
        applyThemeAndLang(readFormIntoConfig(), appState ? appState.systemDark : true);
        updateDirtyAndPreview();
      };

      $(""btnTogglePass"").onclick = function () {
        var pwd = $(""proxyPass"");
        pwd.type = pwd.type === ""password"" ? ""text"" : ""password"";
        this.textContent = pwd.type === ""password"" ? t(""btnShow"") : t(""btnHide"");
      };

      $(""btnToggleDrawer"").onclick = function () {
        var d = $(""jsonDrawer"");
        d.hidden = !d.hidden;
        this.setAttribute(""aria-expanded"", d.hidden ? ""false"" : ""true"");
      };
      $(""btnCloseDrawer"").onclick = function () {
        $(""jsonDrawer"").hidden = true;
        $(""btnToggleDrawer"").setAttribute(""aria-expanded"", ""false"");
      };

      $(""btnCopyJson"").onclick = function () {
        if (navigator.clipboard) {
          navigator.clipboard.writeText($(""jsonPreviewCode"").textContent).then(function () {
            showToast(t(""toastCopied""), ""ok"");
          });
        }
      };

      $(""btnTopSave"").onclick = saveCurrentConfig;

      $(""btnTopLaunch"").onclick = function () {
        var btn = this;
        btn.disabled = true;
        apiCall(""POST"", ""/api/launch"", readFormIntoConfig()).then(function (res) {
          if (res.state) {
            savedJsonSnapshot = JSON.stringify(res.state.config, null, 2);
            populateForm(res.state.config);
            renderStatusChips(res.state);
          }
          var msg = (res.result && res.result.Message) ? res.result.Message : ""Done"";
          showToast(msg, res.ok ? ""ok"" : ""err"");
        }).catch(function (err) {
          showToast(err.message, ""err"");
        }).finally(function () {
          btn.disabled = false;
        });
      };

      $(""btnTestConn"").onclick = function () {
        var btn = this;
        var resEl = $(""probeResult"");
        btn.disabled = true;
        btn.textContent = t(""btnTesting"");
        resEl.className = ""probe-result"";
        resEl.textContent = ""..."";
        var cur = readFormIntoConfig();
        apiCall(""POST"", ""/api/test"", cur.proxy).then(function (data) {
          var r = data.result || {};
          if (r.Success) {
            resEl.className = ""probe-result ok"";
            resEl.textContent = ""PASS ("" + r.ProtocolDetected + "") · "" + r.LatencyMs + "" ms"";
          } else {
            resEl.className = ""probe-result fail"";
            resEl.textContent = ""FAIL: "" + (r.ErrorMessage || ""Error"");
          }
        }).catch(function (err) {
          resEl.className = ""probe-result fail"";
          resEl.textContent = err.message;
        }).finally(function () {
          btn.disabled = false;
          btn.textContent = t(""btnTestConn"");
        });
      };

      $(""btnScanProxies"").onclick = function () {
        var btn = this;
        btn.disabled = true;
        btn.textContent = t(""btnScanning"");
        apiCall(""POST"", ""/api/scan"", {}).then(function (data) {
          renderScanResults(data.proxies || []);
        }).catch(function (err) {
          showToast(err.message, ""err"");
        }).finally(function () {
          btn.disabled = false;
          btn.textContent = t(""btnScanProxies"");
        });
      };

      function toggleBridge() {
        apiCall(""POST"", ""/api/bridge/toggle"", {}).then(function (data) {
          if (data.state) renderStatusChips(data.state);
        }).catch(function (err) { showToast(err.message, ""err""); });
      }
      $(""btnBridgeToggle"").onclick = toggleBridge;
      $(""btnChipBridgeToggle"").onclick = toggleBridge;

      $(""btnChipCopyBridge"").onclick = function () {
        if (appState && appState.bridge && appState.bridge.BridgeUrl && navigator.clipboard) {
          navigator.clipboard.writeText(appState.bridge.BridgeUrl).then(function () {
            showToast(appState.bridge.BridgeUrl + "" - "" + t(""toastCopied""), ""ok"");
          });
        }
      };

      $(""btnToggleBreaker"").onclick = function () {
        apiCall(""POST"", ""/api/bridge/breaker"", {}).then(function (data) {
          if (data.state) renderStatusChips(data.state);
        }).catch(function (err) { showToast(err.message, ""err""); });
      };

      $(""btnBannerResetBreaker"").onclick = function () {
        apiCall(""POST"", ""/api/bridge/breaker"", { broken: false }).then(function (data) {
          if (data.state) {
            populateForm(data.state.config);
            renderStatusChips(data.state);
          }
        }).catch(function (err) { showToast(err.message, ""err""); });
      };

      function fixCodex() {
        apiCall(""POST"", ""/api/codex/fix"", {}).then(function (data) {
          if (data.state) renderStatusChips(data.state);
          var msg = (data.result && data.result.Message) ? data.result.Message : ""OK"";
          showToast(msg, data.ok ? ""ok"" : ""err"");
        }).catch(function (err) { showToast(err.message, ""err""); });
      }
      $(""btnFixCodex"").onclick = fixCodex;
      $(""btnChipFixCodex"").onclick = fixCodex;

      function startLoginWindow() {
        var secs = parseInt($(""tempSysSec"").value, 10) || 20;
        apiCall(""POST"", ""/api/login-window"", { seconds: secs }).then(function (data) {
          if (data.state) renderStatusChips(data.state);
          showToast(""SysProxy enabled ("" + data.remainingSeconds + ""s)"", ""ok"");
        }).catch(function (err) { showToast(err.message, ""err""); });
      }

      function restoreLoginWindow() {
        apiCall(""POST"", ""/api/login-restore"", {}).then(function (data) {
          if (data.state) renderStatusChips(data.state);
          showToast(""SysProxy restored"", ""ok"");
        }).catch(function (err) { showToast(err.message, ""err""); });
      }

      $(""btnLoginWindow"").onclick = startLoginWindow;
      $(""btnLoginRestore"").onclick = restoreLoginWindow;
      $(""btnChipLoginAction"").onclick = function () {
        if (appState && appState.loginWindow && appState.loginWindow.active) {
          restoreLoginWindow();
        } else {
          startLoginWindow();
        }
      };

      $(""btnTakeoverShortcuts"").onclick = function () {
        apiCall(""POST"", ""/api/shortcuts/takeover"", {}).then(function (data) {
          if (data.state) {
            savedJsonSnapshot = JSON.stringify(data.state.config, null, 2);
            populateForm(data.state.config);
            renderStatusChips(data.state);
          }
          showToast((data.result && data.result.Message) || ""OK"", data.ok ? ""ok"" : ""err"");
        }).catch(function (err) { showToast(err.message, ""err""); });
      };

      function doFullRestore() {
        askConfirm(t(""confirmRestoreTitle""), t(""confirmRestoreBody""), function () {
          apiCall(""POST"", ""/api/shortcuts/restore"", {}).then(function (data) {
            if (data.state) {
              savedJsonSnapshot = JSON.stringify(data.state.config, null, 2);
              populateForm(data.state.config);
              renderStatusChips(data.state);
            }
            var msg = (data.shortcuts && data.shortcuts.Message) ? data.shortcuts.Message : ""Restored"";
            showToast(msg, data.ok ? ""ok"" : ""err"");
          }).catch(function (err) { showToast(err.message, ""err""); });
        });
      }
      $(""btnRestoreAll"").onclick = doFullRestore;
      $(""btnTopRestore"").onclick = doFullRestore;
      $(""btnTopReset"").onclick = function () {
        askConfirm(t(""confirmResetTitle""), t(""confirmResetBody""), function () {
          apiCall(""POST"", ""/api/reset"", {}).then(function (st) {
            savedJsonSnapshot = JSON.stringify(st.config, null, 2);
            applyThemeAndLang(st.config, st.systemDark);
            populateForm(st.config);
            renderStatusChips(st);
            showToast(t(""toastSaved""), ""ok"");
          }).catch(function (err) { showToast(err.message, ""err""); });
        });
      };

      $(""btnOpenConfigDir"").onclick = function () {
        apiCall(""POST"", ""/api/open-path"", { target: ""config_dir"" }).catch(function (e) { showToast(e.message, ""err""); });
      };
      $(""btnOpenWizard"").onclick = function () {
        apiCall(""POST"", ""/api/open-path"", { target: ""wizard"" }).catch(function (e) { showToast(e.message, ""err""); });
      };
      $(""btnOpenLogDir"").onclick = function () {
        apiCall(""POST"", ""/api/open-path"", { target: ""logs"" }).catch(function (e) { showToast(e.message, ""err""); });
      };

      function runDoctor(applyFix) {
        $(""btnRunDoctor"").disabled = true;
        $(""btnDoctorFix"").disabled = true;
        apiCall(""POST"", ""/api/doctor"", { fix: !!applyFix }).then(function (data) {
          if (data.report) renderDoctorReport(data.report);
          if (data.state) renderStatusChips(data.state);
        }).catch(function (err) {
          showToast(err.message, ""err"");
        }).finally(function () {
          $(""btnRunDoctor"").disabled = false;
          $(""btnDoctorFix"").disabled = false;
        });
      }
      $(""btnRunDoctor"").onclick = function () { runDoctor(false); };
      $(""btnDoctorFix"").onclick = function () { runDoctor(true); };

      $(""btnRefreshLogs"").onclick = refreshLogs;
      $(""btnPauseLogs"").onclick = function () {
        logsPaused = !logsPaused;
        this.textContent = t(logsPaused ? ""btnResumeLogs"" : ""btnPauseLogs"");
      };
      $(""btnCopyLogs"").onclick = function () {
        if (navigator.clipboard) {
          navigator.clipboard.writeText($(""appLogsPre"").textContent).then(function () {
            showToast(t(""toastCopied""), ""ok"");
          });
        }
      };

      loadInitialState();
      setInterval(function () {
        if (!authToken) return;
        apiCall(""GET"", ""/api/state"").then(renderStatusChips).catch(function () { });
        refreshLogs();
      }, 2000);
    })();
  </script>
</body>
</html>
";
        }
    }
}
