'use strict';

/* =====================================================================
   Autowinstapp — локальный генератор autounattend.xml
   Состояние формы повторяет набор полей генератора, поэтому файлы
   совместимы, а разметку можно править вручную.
   ===================================================================== */

const state = {};
const ui = {
  accounts: 2,
  scripts: { System: 1, DefaultUser: 1, FirstLogon: 1, UserOnce: 1 }
};
const CHECKBOX_NAMES = new Set();
const CHECKBOX_ONLY_DEFAULTS = new Set();

const CHROME = {
  ru: {
    title: 'Autowinstapp — генератор autounattend.xml',
    import: 'Импорт XML',
    importTitle: 'Импортировать настройки из ранее созданного файла',
    presets: 'Пресеты <span class="caret">▾</span>',
    preview: 'Предпросмотр',
    inject: 'Вшить в ISO…',
    generate: 'Скачать XML',
    presetDefault: '<span class="preset-title">По умолчанию</span> <small>Сбросить всё</small>',
    presetMinimal: '<span class="preset-title">Минимальный набор</span> <small>Только необходимое</small>',
    presetLocal: '<span class="preset-title">Один локальный пользователь</span> <small>Example без пароля</small>',
    presetSave: 'Сохранить как пресет…',
    presetSaveHint: 'Текущие настройки формы',
    presetTitle: 'Сохранить пресет',
    presetNameLabel: 'Название пресета',
    presetPlaceholder: 'Например, «Рабочая машина»',
    presetHint: 'Пресет сохранит текущие значения формы и появится в меню «Пресеты».',
    presetCancel: 'Отмена',
    presetSaveButton: 'Сохранить',
    presetSaved: 'Пресет сохранён: ',
    presetDeleted: 'Пресет удалён: ',
    presetApplied: 'Пресет применён: ',
    presetNameRequired: 'Введите название пресета.',
    presetDelete: 'Удалить пресет',
    presetConfirmDelete: (name) => `Удалить пресет «${name}»?`,
    sideTitle: 'Разделы',
    sideNote: 'Все настройки применяются в одном файле. Скачайте его и положите в корень установочной флешки.',
    sideMuted: 'Генерация выполняется локально, интернет не нужен.',
    previewTitle: 'Предпросмотр autounattend.xml',
    copy: 'Копировать',
    close: 'Закрыть',
    pageFoot: 'На основе открытой библиотеки <a href="https://github.com/cschneegans/unattend-generator" target="_blank" rel="noreferrer">unattend-generator</a> (MIT).',
    support: 'Поддержать автора',
    busy: 'Генерация…',
    language: 'Язык интерфейса',
    themeLight: 'Включить светлую тему',
    themeDark: 'Включить тёмную тему',
    modeAnswer: 'Установка',
    modeCapture: 'Снимок',
    home: 'Главная',
    homeTitle: 'Что нужно сделать?',
    homeLead: 'Autowinstapp собирает файл ответов, делает снимок установленных программ и настроек и переносит их на чистую Windows.',
    homeHint: 'Сценарий «переустановить и получить как было»: сначала «Снимок», затем «Установка» с приложенным снимком.',
    cardAnswerTitle: 'Установка Windows',
    cardAnswerDesc: 'Файл ответов autounattend.xml: разделы, пользователи, настройки, вшивание в ISO.',
    cardAnswerOut: 'На выходе: autounattend.xml или готовый ISO-образ',
    cardCaptureTitle: 'Снимок системы',
    cardCaptureDesc: 'Программы из winget, их данные и параметры Windows, проверка пакета и сборка ISO с ним.',
    cardCaptureOut: 'На выходе: пакет снимка и установка с ним',
    steps: 'Шаги',
    isoTitle: 'Что вшить в ISO',
    isoAnswer: 'Файл ответов autounattend.xml',
    isoAnswerHint: 'Разделы, пользователи и настройки с вкладки «Установка».',
    isoPackage: 'Снимок: программы, данные и настройки Windows',
    isoNoPackage: 'Снимок не выбран. Сохраните его на вкладке «Создание снимка».',
    isoNoteAnswer: 'В образ попадёт только файл ответов: установка Windows пройдёт автоматически, но программы из снимка устанавливаться не будут.',
    isoNotePackage: 'В образ попадёт только снимок: Windows установится как обычно — диск, редакцию и язык вы выбираете сами. Программы, данные и настройки применятся при первом входе.',
    isoNoteBoth: 'В образ попадут файл ответов и снимок: установка пройдёт автоматически, программы и настройки применятся при первом входе.',
    isoCancel: 'Отмена',
    isoBuild: 'Собрать ISO…'
  },
  en: {
    title: 'Autowinstapp — autounattend.xml generator',
    import: 'Import XML',
    importTitle: 'Import settings from a previously created file',
    presets: 'Presets <span class="caret">▾</span>',
    preview: 'Preview',
    inject: 'Inject into ISO…',
    generate: 'Download XML',
    presetDefault: '<span class="preset-title">Defaults</span> <small>Reset everything</small>',
    presetMinimal: '<span class="preset-title">Minimal set</span> <small>Only the essentials</small>',
    presetLocal: '<span class="preset-title">Single local user</span> <small>Example without password</small>',
    presetSave: 'Save as preset…',
    presetSaveHint: 'Current form values',
    presetTitle: 'Save preset',
    presetNameLabel: 'Preset name',
    presetPlaceholder: 'For example, “Work machine”',
    presetHint: 'The preset stores the current form values and appears in the “Presets” menu.',
    presetCancel: 'Cancel',
    presetSaveButton: 'Save',
    presetSaved: 'Preset saved: ',
    presetDeleted: 'Preset deleted: ',
    presetApplied: 'Preset applied: ',
    presetNameRequired: 'Enter a preset name.',
    presetDelete: 'Delete preset',
    presetConfirmDelete: (name) => `Delete the preset “${name}”?`,
    sideTitle: 'Sections',
    sideNote: 'All settings are written to a single file. Put it in the root of the installation USB drive.',
    sideMuted: 'Generation runs locally; no internet connection is required.',
    previewTitle: 'autounattend.xml preview',
    copy: 'Copy',
    close: 'Close',
    pageFoot: 'Based on the open-source <a href="https://github.com/cschneegans/unattend-generator" target="_blank" rel="noreferrer">unattend-generator</a> library (MIT).',
    support: 'Support the author',
    busy: 'Generating…',
    language: 'Interface language',
    themeLight: 'Switch to light theme',
    themeDark: 'Switch to dark theme',
    modeAnswer: 'Setup',
    modeCapture: 'Snapshot',
    home: 'Home',
    homeTitle: 'What do you want to do?',
    homeLead: 'Autowinstapp builds an answer file, takes a snapshot of installed programs and settings, and transfers them to a clean Windows.',
    homeHint: 'The “reinstall and get it back as it was” scenario: take a “Snapshot” first, then use “Setup” with the snapshot attached.',
    cardAnswerTitle: 'Windows setup',
    cardAnswerDesc: 'autounattend.xml answer file: partitions, users, settings, injection into an ISO.',
    cardAnswerOut: 'Result: autounattend.xml or a ready ISO image',
    cardCaptureTitle: 'System snapshot',
    cardCaptureDesc: 'Programs from winget, their data and Windows preferences, package check and ISO build with it.',
    cardCaptureOut: 'Result: a snapshot package and a setup with it',
    steps: 'Steps',
    isoTitle: 'What to embed into the ISO',
    isoAnswer: 'Answer file autounattend.xml',
    isoAnswerHint: 'Sections, accounts and settings from the “Setup” tab.',
    isoPackage: 'Snapshot: programs, their data and Windows settings',
    isoNoPackage: 'No snapshot selected. Save one on the “Snapshot” tab.',
    isoNoteAnswer: 'Only the answer file goes into the image: Windows installs automatically, but the snapshot programs are not installed.',
    isoNotePackage: 'Only the snapshot goes into the image: Windows installs interactively — you choose the disk, edition and language. Programs, data and settings are applied at first sign-in.',
    isoNoteBoth: 'The answer file and the snapshot go into the image: Windows installs automatically, and programs and settings are applied at first sign-in.',
    isoCancel: 'Cancel',
    isoBuild: 'Build the ISO…'
  }
};

const SUN_ICON = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>';
const MOON_ICON = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12.8A8.5 8.5 0 1 1 11.2 3a6.5 6.5 0 0 0 9.8 9.8Z"/></svg>';

let DEFAULTS = {};
let META = null;
let lang = 'ru';
let theme = 'light';

const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => Array.from(root.querySelectorAll(selector));

const esc = (value) => String(value ?? '').replace(/[&<>"']/g, (ch) => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
}[ch]));

/* ------------------------------ theme & language ------------------------------ */

function applyTheme(value, persist = true) {
  theme = value === 'dark' ? 'dark' : 'light';
  document.documentElement.dataset.theme = theme;
  if (persist) {
    localStorage.setItem('autoinstall.theme', theme);
  }
  const button = $('#btn-theme');
  if (button) {
    button.innerHTML = theme === 'dark' ? SUN_ICON : MOON_ICON;
    button.title = theme === 'dark' ? CHROME[lang].themeLight : CHROME[lang].themeDark;
    button.setAttribute('aria-label', button.title);
  }
  if (window.chrome?.webview) {
    window.chrome.webview.postMessage({ type: 'theme', dark: theme === 'dark' });
  }
}

function applyChrome() {
  const c = CHROME[lang];
  document.title = c.title;
  $('#btn-import').textContent = c.import;
  $('#btn-import').title = c.importTitle;
  $('#btn-presets').innerHTML = c.presets;
  $('#btn-preview').textContent = c.preview;
  $('#btn-inject').textContent = c.inject;
  $('#btn-inject').hidden = !isHosted();
  $('#btn-generate').textContent = c.generate;
  const presets = $$('#preset-menu [data-preset]');
  if (presets[0]) presets[0].innerHTML = c.presetDefault;
  if (presets[1]) presets[1].innerHTML = c.presetMinimal;
  if (presets[2]) presets[2].innerHTML = c.presetLocal;
  renderCustomPresets();
  $('#side-title').textContent = c.sideTitle;
  $('#side-note').textContent = c.sideNote;
  $('#side-muted').textContent = c.sideMuted;
  $('#preview-title').textContent = c.previewTitle;
  $('#btn-copy-preview').textContent = c.copy;
  $('#btn-close-preview').textContent = c.close;
  $('#page-foot').innerHTML = c.pageFoot;
  for (const link of $$('.support-link')) link.textContent = c.support;
  $('#busy-text').textContent = c.busy;
  $('#lang-switch').setAttribute('aria-label', c.language);
  for (const button of $$('#lang-switch [data-lang]')) {
    button.classList.toggle('active', button.dataset.lang === lang);
    button.setAttribute('aria-pressed', String(button.dataset.lang === lang));
  }
  const modeLabels = { answer: c.modeAnswer, capture: c.modeCapture };
  for (const button of $$('#modes [data-mode]')) {
    button.textContent = modeLabels[button.dataset.mode] ?? button.dataset.mode;
  }
  const homeButton = $('#btn-home');
  if (homeButton) {
    homeButton.title = c.home;
    homeButton.setAttribute('aria-label', c.home);
  }
  $('#iso-title').textContent = c.isoTitle;
  $('#iso-answer-label').textContent = c.isoAnswer;
  $('#iso-answer-hint').textContent = c.isoAnswerHint;
  $('#iso-package-label').textContent = c.isoPackage;
  $('#btn-iso-cancel').textContent = c.isoCancel;
  $('#btn-iso-build').textContent = c.isoBuild;
  renderIsoDialog();
  applyTheme(theme, false);
}

function translateDom(root) {
  if (lang !== 'en' || !root) return;
  const dictionary = window.I18N_EN ?? {};
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const node of nodes) {
    if (node.parentElement?.closest('script, style, code, pre, textarea')) continue;
    const raw = node.nodeValue ?? '';
    const text = raw.trim();
    if (!text || dictionary[text] === undefined) continue;
    node.nodeValue = raw.replace(text, dictionary[text]);
  }
  for (const element of root.querySelectorAll('[placeholder], [title], [aria-label]')) {
    for (const attribute of ['placeholder', 'title', 'aria-label']) {
      const value = element.getAttribute(attribute);
      if (value && dictionary[value] !== undefined) {
        element.setAttribute(attribute, dictionary[value]);
      }
    }
  }
}

function localizeGenerated() {
  if (lang !== 'en') return;
  translateDom($('#sections'));
  translateDom($('#nav'));
}

function localizeNode(node) {
  if (lang === 'en' && node) translateDom(node);
}

function setLanguage(value) {
  lang = value === 'en' ? 'en' : 'ru';
  localStorage.setItem('autoinstall.lang', lang);
  document.documentElement.lang = lang;
  const toastElement = $('#toast');
  if (toastElement) { toastElement.className = ''; toastElement.textContent = ''; }
  const scroll = window.scrollY;
  applyChrome();
  renderAll();
  renderHome();
  window.Snapshot?.render();
  window.scrollTo(0, scroll);
}

function localizeMessage(message) {
  if (lang !== 'en') return message;
  if (window.I18N_MSG?.[message]) return window.I18N_MSG[message];
  for (const [prefix, translated] of window.I18N_PREFIX ?? []) {
    if (message.startsWith(prefix)) return translated + message.slice(prefix.length);
  }
  return message;
}

/* ------------------------------ helpers ------------------------------ */

function cb(name, label, hint = '') {
  CHECKBOX_NAMES.add(name);
  return `<label class="check"${hint ? ` title="${esc(hint)}"` : ''}><input type="checkbox" name="${name}" ${state[name] ? 'checked' : ''}><span>${label}</span></label>`;
}

function rg(name, label, options, cls = '') {
  return `<div class="field"><div class="label">${label}</div><div class="radios ${cls}">` +
    options.map(([value, text]) =>
      `<label class="radio"><input type="radio" name="${esc(name)}" value="${esc(value)}" ${String(state[name] ?? '') === String(value) ? 'checked' : ''}><span>${text}</span></label>`
    ).join('') + '</div></div>';
}

function sel(name, label, items, hint = '') {
  const options = items.map((item) =>
    `<option value="${esc(item.id)}" ${String(state[name] ?? '') === String(item.id) ? 'selected' : ''}>${esc(item.name)}</option>`
  ).join('');
  return `<div class="field"><div class="label">${label}</div><select name="${esc(name)}">${options}</select>${hint ? `<div class="hint">${hint}</div>` : ''}</div>`;
}

function txt(name, label, options = {}) {
  const { placeholder = '', type = 'text', hint = '', maxlength = null, width = '' } = options;
  return `<div class="field"${width ? ` style="flex:0 0 ${width}"` : ''}><div class="label">${label}</div>` +
    `<input type="${type}" name="${esc(name)}" value="${esc(state[name] ?? '')}" placeholder="${esc(placeholder)}"${maxlength ? ` maxlength="${maxlength}"` : ''}>` +
    `${hint ? `<div class="hint">${hint}</div>` : ''}</div>`;
}

function num(name, label, suffix = '', hint = '') {
  return `<div class="field small"><div class="label">${label}</div><div class="with-suffix">` +
    `<input type="number" name="${esc(name)}" value="${esc(state[name] ?? '')}" min="0">` +
    `${suffix ? `<span class="suffix">${suffix}</span>` : ''}</div>${hint ? `<div class="hint">${hint}</div>` : ''}</div>`;
}

function ta(name, label, options = {}) {
  const { rows = 6, hint = '', placeholder = '' } = options;
  return `<div class="field"><div class="label">${label}</div>` +
    `<textarea name="${esc(name)}" rows="${rows}" spellcheck="false" placeholder="${esc(placeholder)}">${esc(state[name] ?? '')}</textarea>` +
    `${hint ? `<div class="hint">${hint}</div>` : ''}</div>`;
}

function sub(when, html) {
  return `<div class="sub" data-when="${when}">${html}</div>`;
}

function note(html) {
  return `<div class="note">${html}</div>`;
}

function checkGrid(items, cls = '') {
  return `<div class="check-grid ${cls}">${items.join('')}</div>`;
}

/* ------------------------------ dynamic lists ------------------------------ */

function accountRow(index) {
  const group = state[`AccountGroup${index}`] ?? 'Users';
  return `<tr>
    <td><input type="text" name="AccountName${index}" value="${esc(state[`AccountName${index}`] ?? '')}" placeholder="Имя"></td>
    <td><input type="text" name="AccountDisplayName${index}" value="${esc(state[`AccountDisplayName${index}`] ?? '')}" placeholder="Отображаемое имя"></td>
    <td><input type="password" name="AccountPassword${index}" value="${esc(state[`AccountPassword${index}`] ?? '')}" placeholder="Пароль"></td>
    <td><select name="AccountGroup${index}">
      <option value="Administrators" ${group === 'Administrators' ? 'selected' : ''}>Администраторы</option>
      <option value="Users" ${group === 'Users' ? 'selected' : ''}>Пользователи</option>
    </select></td>
    <td><button type="button" class="icon-btn" data-action="remove-account" data-index="${index}" title="Удалить">×</button></td>
  </tr>`;
}

function accountsHtml() {
  const rows = [];
  for (let i = 0; i < ui.accounts; i++) rows.push(accountRow(i));
  return `<table class="grid-table">
    <thead><tr><th>Имя</th><th>Отображаемое имя</th><th>Пароль</th><th>Группа</th><th></th></tr></thead>
    <tbody>${rows.join('')}</tbody>
  </table>
  <button type="button" class="add-btn" data-action="add-account">+ Добавить учётную запись</button>`;
}

const SCRIPT_TYPES = {
  Cmd: 'CMD',
  Ps1: 'PowerShell',
  Reg: 'REG',
  Vbs: 'VBScript'
};

function scriptRowsHtml(phase) {
  const count = ui.scripts[phase];
  const allowed = phase === 'DefaultUser' ? ['Cmd', 'Ps1', 'Reg'] : ['Cmd', 'Ps1', 'Reg', 'Vbs'];
  const rows = [];
  for (let i = 0; i < count; i++) {
    const type = state[`${phase}ScriptType${i}`] ?? 'Cmd';
    const options = allowed.map((t) => `<option value="${t}" ${type === t ? 'selected' : ''}>${SCRIPT_TYPES[t]}</option>`).join('');
    rows.push(`<div class="script-row">
      <div class="script-type"><select name="${phase}ScriptType${i}">${options}</select></div>
      <div class="script-body"><textarea name="${phase}Script${i}" rows="4" spellcheck="false" placeholder="Содержимое скрипта">${esc(state[`${phase}Script${i}`] ?? '')}</textarea></div>
      <button type="button" class="icon-btn" data-action="remove-script" data-phase="${phase}" data-index="${i}" title="Удалить">×</button>
    </div>`);
  }
  return rows.join('') +
    `<button type="button" class="add-btn" data-action="add-script" data-phase="${phase}">+ Добавить скрипт</button>`;
}

/* ================================ sections ================================ */

const SECTIONS = [];

SECTIONS.push({
  id: 'lang',
  title: 'Язык и клавиатура',
  desc: 'Язык интерфейса должен совпадать с языком установочного ISO-образа Windows.',
  body: () => `
    ${rg('LanguageMode', 'Настройка языка', [
      ['Unattended', 'Задать язык, регион и раскладки автоматически'],
      ['Interactive', 'Выбирать интерактивно в Windows Setup']
    ])}
    ${sub('LanguageMode=Unattended', `
      ${sel('UILanguage', 'Язык интерфейса Windows', META.languages)}
      <div class="inline-controls">
        ${sel('Locale', 'Язык и регион (форматы дат, чисел)', META.locales)}
        ${sel('Keyboard', 'Раскладка клавиатуры', META.keyboards)}
      </div>
      <div class="divider"></div>
      ${cb('UseKeyboard2', 'Добавить вторую раскладку клавиатуры')}
      ${sub('UseKeyboard2=true', `
        <div class="inline-controls">
          ${sel('Locale2', 'Язык и регион для второй раскладки', META.locales)}
          ${sel('Keyboard2', 'Вторая раскладка', META.keyboards)}
        </div>
      `)}
      ${cb('UseKeyboard3', 'Добавить третью раскладку клавиатуры')}
      ${sub('UseKeyboard3=true', `
        <div class="inline-controls">
          ${sel('Locale3', 'Язык и регион для третьей раскладки', META.locales)}
          ${sel('Keyboard3', 'Третья раскладка', META.keyboards)}
        </div>
      `)}
      <div class="divider"></div>
      ${sel('GeoLocation', 'Географическое положение (GeoID)', META.geos)}
    `)}
  `
});

SECTIONS.push({
  id: 'install',
  title: 'Установка и разметка диска',
  desc: 'Выбор редакции, автоматическая разметка диска и параметры этапа Windows PE.',
  body: () => `
    ${rg('PEMode', 'Режим этапа Windows PE', [
      ['Default', 'Стандартный запуск Windows Setup (разметка диска вручную)'],
      ['Generated', 'Сгенерировать pe.cmd: автоматическая разметка и установка'],
      ['Script', 'Свой .cmd-скрипт для всего этапа Windows PE']
    ])}

    ${sub('PEMode=Default', `
      ${rg('WindowsEditionMode', 'Ключ продукта для установки', [
        ['Interactive', 'Ввести ключ вручную в Windows Setup'],
        ['Generic', 'Использовать универсальный ключ для редакции'],
        ['Custom', 'Указать другой ключ продукта'],
        ['Firmware', 'Использовать ключ из BIOS/UEFI']
      ])}
      ${sub('WindowsEditionMode=Generic', sel('WindowsEdition', 'Редакция Windows', META.editions))}
      ${sub('WindowsEditionMode=Custom', txt('ProductKey', 'Ключ продукта', { placeholder: 'XXXXX-XXXXX-XXXXX-XXXXX-XXXXX', maxlength: 29 }))}
      <div class="divider"></div>
      ${cb('BypassRequirementsCheck', 'Обойти проверку требований Windows 11 (TPM, Secure Boot, RAM)')}
      ${cb('UseConfigurationSet', 'Использовать набор конфигурации (distribution share)')}
    `)}

    ${sub('PEMode=Generated', `
      <div class="divider"></div>
      <div class="label" style="font-weight:600;font-size:13.5px;color:#26364d">Устанавливаемый образ</div>
      ${rg('InstallFromMode', 'Выбор образа Windows', [
        ['Edition', 'По редакции'],
        ['Name', 'По имени образа'],
        ['Index', 'По индексу образа'],
        ['Interactive', 'Выбирать в Windows Setup']
      ], 'inline')}
      ${sub('InstallFromMode=Edition', sel('InstallFromEdition', 'Редакция', META.editions))}
      ${sub('InstallFromMode=Name', txt('InstallFromName', 'Имя образа', { placeholder: 'Windows 11 Pro' }))}
      ${sub('InstallFromMode=Index', num('InstallFromIndex', 'Индекс образа', '', 'Например, 1'))}

      <div class="divider"></div>
      <div class="label" style="font-weight:600;font-size:13.5px;color:#26364d">Параметры установки</div>
      ${checkGrid([
        cb('Disable8Dot3Names', 'Отключить короткие имена 8.3'),
        cb('DisableDefender', 'Отключить Windows Defender'),
        cb('PauseBeforeFormatting', 'Пауза перед разметкой и форматированием диска'),
        cb('PauseBeforeReboot', 'Пауза перед перезагрузкой в конце этапа PE'),
        cb('CompactOs', 'Применять образ в компактном режиме (Compact OS)'),
        cb('SkipIntegrityCheck', 'Пропустить проверку целостности образа')
      ])}

      <div class="divider"></div>
      ${rg('PartitionMode', 'Разметка диска', [
        ['Unattended', 'Автоматически разметить и отформатировать диск'],
        ['Custom', 'Свой скрипт diskpart'],
        ['Interactive', 'Размечать вручную в Windows Setup']
      ])}

      ${sub('PartitionMode=Unattended', `
        ${rg('TargetDiskMode', 'Выбор целевого диска', [
          ['Generated', 'По критериям (сгенерировать скрипт выбора)'],
          ['Script', 'Свой .vbs-скрипт выбора диска'],
          ['Interactive', 'Ввести номер диска вручную в Windows Setup']
        ])}
        ${sub('TargetDiskMode=Generated', `
          <div class="check-grid">
            ${cb('TargetDiskNoPartitions', 'На диске не должно быть существующих разделов')}
            ${cb('TargetDiskInterfaceType', 'Интерфейс SATA, SCSI, SAS или NVMe')}
            ${cb('TargetDiskMediaType', 'Тип носителя — фиксированный жёсткий диск')}
          </div>
          ${cb('TargetDiskSize', 'Диск должен иметь указанный размер')}
          ${sub('TargetDiskSize=true', `<div class="inline-controls">${num('TargetDiskMinSize', 'Минимальный размер', 'ГБ')}${num('TargetDiskMaxSize', 'Максимальный размер', 'ГБ')}</div>`)}
          ${cb('TargetDiskIndex', 'Диск должен иметь указанный номер')}
          ${sub('TargetDiskIndex=true', num('TargetDisk', 'Номер диска', '', '0 — первый диск'))}
        `)}
        ${sub('TargetDiskMode=Script', ta('TargetDiskScript', 'VBScript выбора целевого диска', { rows: 10, hint: 'Скрипт должен вернуть номер диска через WScript.Echo. При ошибке — ненулевой код выхода.' }))}
        ${sub('TargetDiskMode=Interactive', note('Номер диска будет запрошен в консоли Windows PE.'))}

        <div class="divider"></div>
        ${rg('PartitionLayout', 'Схема разделов', [
          ['Automatic', 'Автоматически'],
          ['GPT', 'GPT (UEFI)'],
          ['MBR', 'MBR (BIOS)']
        ], 'inline')}
        <div class="inline-controls">
          ${num('SystemSize', 'Размер системного раздела', 'ГБ')}
        </div>
        ${rg('RecoveryMode', 'Раздел восстановления', [
          ['Partition', 'Создать раздел восстановления (Windows RE)'],
          ['None', 'Не создавать раздел восстановления']
        ])}
        ${sub('RecoveryMode=Partition', num('RecoverySize', 'Размер раздела восстановления', 'МБ'))}
      `)}

      ${sub('PartitionMode=Custom', ta('DiskpartScript', 'Скрипт diskpart', { rows: 10, hint: 'Содержимое скрипта diskpart, который выполнится на этапе Windows PE.' }))}
      ${sub('PartitionMode=Interactive', note('Разметка диска будет выполняться вручную в Windows Setup.'))}

      <div class="divider"></div>
      ${rg('PagingFileMode', 'Файл подкачки', [
        ['Automatic', 'Управлять размером автоматически'],
        ['Custom', 'Задать размеры вручную'],
        ['None', 'Не использовать файл подкачки']
      ])}
      ${sub('PagingFileMode=Custom', `
        <div class="inline-controls">
          ${num('InitPagingFileSize', 'Исходный размер', 'МБ')}
          ${num('MaxPagingFileSize', 'Максимальный размер', 'МБ')}
        </div>
      `)}
    `)}

    ${sub('PEMode=Script', ta('PEScript', 'Скрипт для всего этапа Windows PE', { rows: 14, hint: 'Скрипт должен разметить диск, сделать его загрузочным и установить Windows.' }))}
  `
});

SECTIONS.push({
  id: 'activation',
  title: 'Активация',
  desc: 'Необязательный ключ активации Windows.',
  body: () => `
    ${cb('UseActivationKey', 'Активировать Windows указанным ключом')}
    ${sub('UseActivationKey=true', txt('ActivationKey', 'Ключ продукта', { placeholder: 'XXXXX-XXXXX-XXXXX-XXXXX-XXXXX', maxlength: 29, hint: 'Если ключ уже указан в разделе установки, повторять его не нужно.' }))}
  `
});

SECTIONS.push({
  id: 'arch',
  title: 'Архитектура процессора',
  desc: 'Можно выбрать несколько архитектур — тогда в одном файле будут компоненты для каждой из них.',
  body: () => `
    <div class="check-grid narrow">
      ${[['x86', '32-битная (x86)'], ['amd64', '64-битная (amd64)'], ['arm64', 'Windows on Arm64']].map(([value, label]) => `
        <label class="check"><input type="checkbox" name="ProcessorArchitecture" value="${value}" ${(state.ProcessorArchitecture || []).includes(value) ? 'checked' : ''}><span>${label}</span></label>
      `).join('')}
    </div>
  `
});

SECTIONS.push({
  id: 'first-run',
  title: 'Первый запуск',
  desc: 'Настройки, влияющие на прохождение OOBE и поведение служебных окон.',
  body: () => `
    ${checkGrid([
      cb('BypassNetworkCheck', 'Разрешить установку Windows 11 без подключения к интернету'),
      cb('HidePowerShellWindows', 'Скрывать окна PowerShell при выполнении скриптов'),
      cb('KeepSensitiveFiles', 'Оставить служебные файлы (unattend.xml и другие) после установки'),
      cb('UseNarrator', 'Запускать экранный диктор (Narrator)')
    ])}
  `
});

SECTIONS.push({
  id: 'computername',
  title: 'Имя компьютера',
  desc: 'Случайное имя, своё имя или генерация скриптом.',
  body: () => `
    ${rg('ComputerNameMode', 'Способ задания имени', [
      ['Random', 'Случайное имя, сгенерированное Windows (например, DESKTOP-ZFAH8Z2)'],
      ['Custom', 'Указать имя компьютера'],
      ['Script', 'Определить имя скриптом'],
      ['Prompt', 'Запросить имя при первом запуске']
    ])}
    ${sub('ComputerNameMode=Custom', txt('ComputerName', 'Имя компьютера', { maxlength: 15, hint: 'До 15 символов, без пробелов и специальных символов.' }))}
    ${sub('ComputerNameMode=Script', ta('ComputerNameScript', 'PowerShell-скрипт, возвращающий имя', { rows: 6 }))}
    ${sub('ComputerNameMode=Prompt', note('Имя будет запрошено в консоли при первом запуске. Используется готовый скрипт генератора.'))}
  `
});

SECTIONS.push({
  id: 'timezone',
  title: 'Часовой пояс',
  desc: 'Можно оставить автоматическое определение по языку и региону.',
  body: () => `
    ${rg('TimeZoneMode', 'Часовой пояс', [
      ['Implicit', 'Определять автоматически по языку и региону'],
      ['Explicit', 'Задать явно']
    ])}
    ${sub('TimeZoneMode=Explicit', sel('TimeZone', 'Часовой пояс', META.zones))}
  `
});

SECTIONS.push({
  id: 'accounts',
  title: 'Учётные записи',
  desc: 'Локальные учётные записи, автоматический вход и пароли.',
  body: () => `
    ${rg('UserAccountMode', 'Учётные записи', [
      ['Unattended', 'Создать локальные («офлайн») учётные записи автоматически'],
      ['Interactive', 'Добавить учётную запись Microsoft вручную в Windows Setup'],
      ['InteractiveLocal', 'Добавить локальную учётную запись вручную в Windows Setup']
    ])}
    ${sub('UserAccountMode=Unattended', `
      <div id="accounts-block">${accountsHtml()}</div>
      <div class="divider"></div>
      ${rg('AutoLogonMode', 'Автоматический вход', [
        ['Own', 'Входить в первую учётную запись администратора из списка выше'],
        ['Builtin', 'Активировать встроенную учётную запись Administrator и входить в неё'],
        ['None', 'Не выполнять автоматический вход']
      ])}
      ${sub('AutoLogonMode=Builtin', txt('BuiltinAdministratorPassword', 'Пароль встроенного администратора', { type: 'password' }))}
      ${cb('ObscurePasswords', 'Кодировать пароли в autounattend.xml в Base64 (PlainText=false)')}
    `)}
  `
});

SECTIONS.push({
  id: 'password-expiration',
  title: 'Срок действия паролей',
  desc: 'Политика истечения срока действия паролей локальных учётных записей.',
  body: () => `
    ${rg('PasswordExpirationMode', 'Срок действия паролей', [
      ['Default', 'Стандартная политика Windows'],
      ['Unlimited', 'Пароли не истекают (рекомендация NIST)'],
      ['Custom', 'Задать максимальный срок вручную']
    ])}
    ${sub('PasswordExpirationMode=Custom', num('PasswordMaxAge', 'Максимальный срок действия', 'дней'))}
  `
});

SECTIONS.push({
  id: 'lockout',
  title: 'Блокировка учётной записи',
  desc: 'Политика блокировки после неудачных попыток входа.',
  body: () => `
    ${rg('LockoutMode', 'Политика блокировки', [
      ['Default', 'Стандартная политика Windows'],
      ['Disabled', 'Не блокировать учётные записи'],
      ['Custom', 'Задать параметры вручную']
    ])}
    ${sub('LockoutMode=Custom', `
      <div class="inline-controls">
        ${num('LockoutThreshold', 'Порог попыток', 'раз')}
        ${num('LockoutDuration', 'Длительность блокировки', 'мин')}
        ${num('LockoutWindow', 'Окно подсчёта попыток', 'мин')}
      </div>
    `)}
  `
});

SECTIONS.push({
  id: 'explorer',
  title: 'Проводник',
  desc: 'Отображение скрытых файлов, расширений и поведение папок.',
  body: () => `
    ${rg('HideFiles', 'Скрытые файлы в Проводнике', [
      ['None', 'Показывать скрытые и защищённые системные файлы'],
      ['HiddenSystem', 'Показывать скрытые файлы, но не системные'],
      ['Hidden', 'Стандартное поведение Windows (скрывать скрытые файлы)']
    ])}
    ${checkGrid([
      cb('ShowFileExtensions', 'Показывать расширения файлов'),
      cb('ClassicContextMenu', 'Классическое контекстное меню (Windows 11)'),
      cb('HideInfoTip', 'Скрывать всплывающие подсказки при наведении'),
      cb('LaunchToThisPC', 'Открывать Проводник на «Этот компьютер»'),
      cb('ShowEndTask', 'Показывать «Завершить задачу» в контекстном меню панели задач')
    ])}
  `
});

SECTIONS.push({
  id: 'taskbar',
  title: 'Панель задач и меню «Пуск»',
  desc: 'Поиск, значки, виджеты и закреплённые элементы.',
  body: () => `
    ${rg('TaskbarSearch', 'Поиск на панели задач', [
      ['Hide', 'Скрыть'],
      ['Icon', 'Только значок'],
      ['Box', 'Поле поиска'],
      ['Label', 'Значок с подписью «Поиск»']
    ], 'inline')}

    <div class="divider"></div>
    ${rg('TaskbarIconsMode', 'Значки на панели задач', [
      ['Default', 'По умолчанию'],
      ['Empty', 'Не закреплять значки'],
      ['Custom', 'Свой XML-файл раскладки']
    ])}
    ${sub('TaskbarIconsMode=Custom', ta('TaskbarIconsXml', 'XML раскладки панели задач', { rows: 8 }))}

    ${checkGrid([
      cb('DisableWidgets', 'Отключить виджеты'),
      cb('LeftTaskbar', 'Расположить панель задач слева'),
      cb('HideTaskViewButton', 'Скрыть кнопку «Представление задач»'),
      cb('ShowAllTrayIcons', 'Показывать все значки в области уведомлений'),
      cb('DisableBingResults', 'Отключить результаты Bing в поиске')
    ])}

    <div class="divider"></div>
    ${rg('StartTilesMode', 'Плитки меню «Пуск» (Windows 10)', [
      ['Default', 'По умолчанию'],
      ['Empty', 'Очистить плитки'],
      ['Custom', 'Свой XML-файл раскладки']
    ])}
    ${sub('StartTilesMode=Custom', ta('StartTilesXml', 'XML раскладки плиток', { rows: 8 }))}

    ${rg('StartPinsMode', 'Закреплённые приложения (Windows 11)', [
      ['Default', 'По умолчанию'],
      ['Empty', 'Очистить закреплённые'],
      ['Custom', 'Свой JSON-файл раскладки']
    ])}
    ${sub('StartPinsMode=Custom', ta('StartPinsJson', 'JSON раскладки меню «Пуск»', { rows: 8 }))}
  `
});

SECTIONS.push({
  id: 'system',
  title: 'Системные настройки',
  desc: 'Оптимизации, службы и параметры безопасности.',
  body: () => `
    ${checkGrid([
      cb('DisableWindowsUpdate', 'Приостановить обновления Windows (задача PauseWindowsUpdate)'),
      cb('DisableUac', 'Отключить контроль учётных записей (UAC)'),
      cb('DisableSac', 'Отключить Smart App Control'),
      cb('DisableSmartScreen', 'Отключить SmartScreen'),
      cb('DisableFastStartup', 'Отключить быстрый запуск'),
      cb('DisableSystemRestore', 'Отключить восстановление системы'),
      cb('EnableLongPaths', 'Включить поддержку длинных путей (>260 символов)'),
      cb('EnableRemoteDesktop', 'Включить удалённый рабочий стол (RDP)'),
      cb('HardenSystemDriveAcl', 'Ограничить доступ к системному диску (удалить группу «Все»)'),
      cb('DeleteJunctions', 'Удалить junctions и символические ссылки'),
      cb('AllowPowerShellScripts', 'Разрешить выполнение PowerShell-скриптов'),
      cb('DisableLastAccess', 'Отключить обновление времени последнего доступа к файлам'),
      cb('PreventAutomaticReboot', 'Запретить автоматическую перезагрузку'),
      cb('TurnOffSystemSounds', 'Отключить системные звуки'),
      cb('DisableAppSuggestions', 'Отключить рекомендованные приложения'),
      cb('PreventDeviceEncryption', 'Запретить автоматическое шифрование устройства'),
      cb('HideEdgeFre', 'Скрыть экран первого запуска Microsoft Edge'),
      cb('DisableEdgeStartupBoost', 'Отключить Edge Startup Boost'),
      cb('MakeEdgeUninstallable', 'Сделать Microsoft Edge удаляемым'),
      cb('DisablePointerPrecision', 'Отключить повышение точности указателя мыши'),
      cb('DeleteWindowsOld', 'Удалить папку Windows.old'),
      cb('DisableAutomaticRestartSignOn', 'Отключить автоматический вход после перезагрузки'),
      cb('DisableWpbt', 'Отключить Windows Platform Binary Table (WPBT)'),
      cb('PreventDeviceApps', 'Запретить автоматическую установку приложений устройств')
    ])}
    <div class="divider"></div>
    ${cb('ProcessAudit', 'Включить аудит процессов')}
    ${sub('ProcessAudit=true', cb('ProcessAuditCommandLine', 'Включать командную строку в события аудита'))}
  `
});

SECTIONS.push({
  id: 'effects',
  title: 'Визуальные эффекты',
  desc: 'Анимации, тени и сглаживание шрифтов.',
  body: () => `
    ${rg('EffectsMode', 'Режим эффектов', [
      ['Default', 'Настройки Windows по умолчанию'],
      ['Appearance', 'Настроить для лучшего внешнего вида'],
      ['Performance', 'Настроить для лучшего быстродействия'],
      ['Custom', 'Выбрать эффекты вручную']
    ])}
    ${sub('EffectsMode=Custom', checkGrid([
      cb('ControlAnimations', 'Анимация элементов управления'),
      cb('AnimateMinMax', 'Анимация сворачивания и разворачивания окон'),
      cb('TaskbarAnimations', 'Анимация панели задач'),
      cb('DWMAeroPeekEnabled', 'Aero Peek'),
      cb('MenuAnimation', 'Анимация меню'),
      cb('TooltipAnimation', 'Анимация всплывающих подсказок'),
      cb('SelectionFade', 'Плавное выделение'),
      cb('DWMSaveThumbnailEnabled', 'Сохранять эскизы окон'),
      cb('CursorShadow', 'Тень курсора'),
      cb('ListviewShadow', 'Тень элементов списков'),
      cb('ThumbnailsOrIcon', 'Показывать эскизы вместо значков'),
      cb('ListviewAlphaSelect', 'Полупрозрачное выделение в списках'),
      cb('DragFullWindows', 'Показывать содержимое окна при перетаскивании'),
      cb('ComboBoxAnimation', 'Анимация раскрытия списков'),
      cb('FontSmoothing', 'Сглаживание шрифтов'),
      cb('ListBoxSmoothScrolling', 'Плавная прокрутка списков'),
      cb('DropShadow', 'Тени значков на рабочем столе')
    ]))}
  `
});

const ICON_NAMES = {
  ControlPanel: 'Панель управления',
  Desktop: 'Рабочий стол',
  Documents: 'Документы',
  Downloads: 'Загрузки',
  Gallery: 'Галерея',
  Home: 'Домой',
  Music: 'Музыка',
  Network: 'Сеть',
  Pictures: 'Изображения',
  RecycleBin: 'Корзина',
  ThisPC: 'Этот компьютер',
  UserFiles: 'Файлы пользователя',
  Videos: 'Видео'
};

SECTIONS.push({
  id: 'desktop-icons',
  title: 'Значки рабочего стола',
  desc: 'Какие значки показывать на рабочем столе.',
  body: () => `
    ${cb('DeleteEdgeDesktopIcon', 'Удалить ярлык Microsoft Edge с рабочего стола')}
    ${rg('DesktopIconsMode', 'Значки', [
      ['Default', 'По умолчанию'],
      ['Custom', 'Выбрать значки вручную']
    ])}
    ${sub('DesktopIconsMode=Custom', checkGrid(
      META.icons.map((icon) => cb('Icon' + icon.id, ICON_NAMES[icon.id] ?? icon.name))
    ))}
  `
});

const FOLDER_NAMES = {
  Settings: 'Параметры',
  FileExplorer: 'Проводник',
  Documents: 'Документы',
  Downloads: 'Загрузки',
  Music: 'Музыка',
  Pictures: 'Изображения',
  Videos: 'Видео',
  Network: 'Сеть',
  PersonalFolder: 'Личная папка'
};

SECTIONS.push({
  id: 'start-folders',
  title: 'Папки в меню «Пуск»',
  desc: 'Папки рядом с кнопкой питания в меню «Пуск».',
  body: () => `
    ${rg('StartFoldersMode', 'Папки', [
      ['Default', 'По умолчанию'],
      ['Custom', 'Выбрать папки вручную']
    ])}
    ${sub('StartFoldersMode=Custom', checkGrid(
      META.folders.map((folder) => cb('StartFolder' + folder.id, FOLDER_NAMES[folder.id] ?? folder.name))
    ))}
  `
});

SECTIONS.push({
  id: 'core-isolation',
  title: 'Изоляция ядра',
  desc: 'Виртуализация на основе безопасности (VBS) и изоляция ядра.',
  body: () => `
    ${rg('CoreIsolationMode', 'Изоляция ядра', [
      ['Enabled', 'Оставить включённой, если поддерживается'],
      ['Disabled', 'Отключить изоляцию ядра']
    ])}
  `
});

SECTIONS.push({
  id: 'vm-tools',
  title: 'Гостевые дополнения виртуальных машин',
  desc: 'Автоматическая установка драйверов и утилит для виртуальных машин.',
  body: () => `
    ${checkGrid([
      cb('VBoxGuestAdditions', 'Oracle VirtualBox Guest Additions'),
      cb('VMwareTools', 'VMware Tools'),
      cb('VirtIoGuestTools', 'VirtIO-драйверы и QEMU Guest Tools'),
      cb('ParallelsTools', 'Parallels Tools')
    ])}
  `
});

SECTIONS.push({
  id: 'wifi',
  title: 'Wi-Fi',
  desc: 'Настройка беспроводного подключения во время установки.',
  body: () => `
    ${rg('WifiMode', 'Настройка Wi-Fi', [
      ['Interactive', 'Настроить вручную в Windows Setup'],
      ['Skip', 'Пропустить настройку Wi-Fi'],
      ['Unattended', 'Подключиться к сети автоматически'],
      ['FromProfile', 'Импортировать XML-профиль WLAN']
    ])}
    ${sub('WifiMode=Unattended', `
      <div class="inline-controls">
        ${txt('WifiName', 'Имя сети (SSID)', { maxlength: 32 })}
        ${txt('WifiPassword', 'Пароль', { maxlength: 63 })}
      </div>
      <div class="inline-controls">
        ${sel('WifiAuthentication', 'Аутентификация', [
          { id: 'Open', name: 'Открытая сеть' },
          { id: 'WPA2PSK', name: 'WPA2-PSK' },
          { id: 'WPA3SAE', name: 'WPA3-SAE' }
        ])}
      </div>
      ${cb('WifiNonBroadcast', 'Сеть со скрытым SSID (non-broadcast)')}
    `)}
    ${sub('WifiMode=FromProfile', ta('WifiProfileXml', 'XML-профиль WLAN', { rows: 12, hint: 'Вставьте содержимое XML-файла профиля сети.' }))}
  `
});

SECTIONS.push({
  id: 'express',
  title: 'Параметры диагностики',
  desc: 'Экран «Параметры конфиденциальности» в OOBE (ProtectYourPC).',
  body: () => `
    ${rg('ExpressSettings', 'Параметры конфиденциальности', [
      ['Interactive', 'Спрашивать при установке'],
      ['EnableAll', 'Включить все параметры'],
      ['DisableAll', 'Отключить все параметры']
    ])}
  `
});

function lockKeyRow(name, label) {
  const initial = state[`${name}Initial`] ?? 'Off';
  const behavior = state[`${name}Behavior`] ?? 'Toggle';
  return `<tr>
    <td style="font-weight:600;white-space:nowrap">${label}</td>
    <td><select name="${name}Initial">
      <option value="Off" ${initial === 'Off' ? 'selected' : ''}>Выключено</option>
      <option value="On" ${initial === 'On' ? 'selected' : ''}>Включено</option>
    </select></td>
    <td><select name="${name}Behavior">
      <option value="Toggle" ${behavior === 'Toggle' ? 'selected' : ''}>Переключать</option>
      <option value="Ignore" ${behavior === 'Ignore' ? 'selected' : ''}>Игнорировать</option>
    </select></td>
  </tr>`;
}

SECTIONS.push({
  id: 'lock-keys',
  title: 'Клавиши-переключатели',
  desc: 'Начальное состояние и поведение клавиш Caps Lock, Num Lock и Scroll Lock.',
  body: () => `
    ${rg('LockKeysMode', 'Настройка клавиш', [
      ['Skip', 'Оставить настройки Windows по умолчанию'],
      ['Configure', 'Задать состояние и поведение клавиш']
    ])}
    ${sub('LockKeysMode=Configure', `
      <table class="grid-table" style="max-width:640px">
        <thead><tr><th>Клавиша</th><th>Начальное состояние</th><th>Поведение</th></tr></thead>
        <tbody>
          ${lockKeyRow('CapsLock', 'Caps Lock')}
          ${lockKeyRow('NumLock', 'Num Lock')}
          ${lockKeyRow('ScrollLock', 'Scroll Lock')}
        </tbody>
      </table>
    `)}
  `
});

SECTIONS.push({
  id: 'sticky-keys',
  title: 'Залипание клавиш',
  desc: 'Параметры специальных возможностей для залипания клавиш.',
  body: () => `
    ${rg('StickyKeysMode', 'Залипание клавиш', [
      ['Default', 'Настройки Windows по умолчанию'],
      ['Disabled', 'Полностью отключить'],
      ['Custom', 'Настроить вручную']
    ])}
    ${sub('StickyKeysMode=Custom', checkGrid([
      cb('StickyKeysHotKeyActive', 'Включить сочетание клавиш для вызова'),
      cb('StickyKeysHotKeySound', 'Звук при нажатии сочетания клавиш'),
      cb('StickyKeysIndicator', 'Показывать индикатор на экране'),
      cb('StickyKeysAudibleFeedback', 'Звуковая обратная связь при нажатии'),
      cb('StickyKeysTriState', 'Трёхпозиционный режим (фиксация двух клавиш)'),
      cb('StickyKeysTwoKeysOff', 'Отключать при нажатии двух клавиш одновременно')
    ]))}
  `
});

SECTIONS.push({
  id: 'appearance',
  title: 'Цвета, обои и экран блокировки',
  desc: 'Тема оформления и персонализация рабочего стола.',
  body: () => `
    ${rg('ColorMode', 'Цветовая тема', [
      ['Default', 'Настройки Windows по умолчанию'],
      ['Custom', 'Задать цвета вручную']
    ])}
    ${sub('ColorMode=Custom', `
      <div class="inline-controls">
        ${sel('SystemColorTheme', 'Тема Windows', [{ id: 'Dark', name: 'Тёмная' }, { id: 'Light', name: 'Светлая' }])}
        ${sel('AppsColorTheme', 'Тема приложений', [{ id: 'Dark', name: 'Тёмная' }, { id: 'Light', name: 'Светлая' }])}
        <div class="field small"><div class="label">Акцентный цвет</div><input type="color" name="AccentColor" value="${esc((state.AccentColor || '#0078D4').toLowerCase())}"></div>
      </div>
      ${checkGrid([
        cb('EnableTransparency', 'Включить прозрачность'),
        cb('AccentColorOnStart', 'Акцентный цвет в меню «Пуск»'),
        cb('AccentColorOnBorders', 'Акцентный цвет на границах окон')
      ])}
    `)}

    <div class="divider"></div>
    ${rg('WallpaperMode', 'Обои рабочего стола', [
      ['Default', 'Оставить по умолчанию'],
      ['Solid', 'Однотонный цвет'],
      ['Script', 'Загрузить изображение скриптом']
    ])}
    ${sub('WallpaperMode=Solid', `<div class="field small"><div class="label">Цвет обоев</div><input type="color" name="WallpaperColor" value="${esc((state.WallpaperColor || '#008080').toLowerCase())}"></div>`)}
    ${sub('WallpaperMode=Script', ta('WallpaperScript', 'PowerShell-скрипт, возвращающий байты изображения', { rows: 8 }))}

    ${rg('LockScreenMode', 'Экран блокировки', [
      ['Default', 'Оставить по умолчанию'],
      ['Script', 'Загрузить изображение скриптом']
    ])}
    ${sub('LockScreenMode=Script', ta('LockScreenScript', 'PowerShell-скрипт, возвращающий байты изображения', { rows: 8 }))}
  `
});

SECTIONS.push({
  id: 'bloatware',
  title: 'Удаляемые приложения',
  desc: 'Встроенные приложения Windows, которые нужно удалить во время установки.',
  body: () => `
    <div class="section-actions">
      <button type="button" class="btn ghost" data-action="select-bloatware">Выбрать все</button>
      <button type="button" class="btn ghost" data-action="clear-bloatware">Снять выбор</button>
    </div>
    <div id="bloatware-grid" class="check-grid narrow">
      ${META.bloatwares.map((app) => cb(app.id, app.name)).join('')}
    </div>
    ${note('Часть приложений зависит от редакции Windows и может отсутствовать в образе — установщик просто пропустит их.')}
  `
});

const SCRIPT_PHASES = [
  ['System', 'Системные скрипты', 'Выполняются в системном контексте до создания учётных записей.'],
  ['DefaultUser', 'Скрипты профиля Default User', 'Изменяют реестр профиля Default User до создания учётных записей.'],
  ['FirstLogon', 'Скрипты первого входа', 'Выполняются при первом входе после установки.'],
  ['UserOnce', 'Скрипты при первом входе пользователя', 'Выполняются при первом входе каждого пользователя.']
];

SECTIONS.push({
  id: 'scripts',
  title: 'Пользовательские скрипты',
  desc: 'Скрипты CMD, PowerShell, REG или VBScript, встраиваемые в файл ответов.',
  body: () => SCRIPT_PHASES.map(([phase, title, description]) => `
    <div class="field">
      <div class="label">${title}</div>
      <div class="hint">${description}</div>
      <div id="scripts-${phase}" style="display:flex;flex-direction:column;gap:10px;margin-top:8px">${scriptRowsHtml(phase)}</div>
    </div>
    <div class="divider"></div>
  `).join('') + cb('RestartExplorer', 'Перезапустить Проводник после применения скриптов')
});

SECTIONS.push({
  id: 'applocker',
  title: 'AppLocker',
  desc: 'Политика ограничения запуска приложений.',
  body: () => `
    ${rg('AppLockerMode', 'Политика AppLocker', [
      ['Skip', 'Не настраивать AppLocker'],
      ['Configure', 'Применить указанную политику']
    ])}
    ${sub('AppLockerMode=Configure', ta('AppLockerPolicyXml', 'XML-политика AppLocker', { rows: 14 }))}
  `
});

SECTIONS.push({
  id: 'output',
  title: 'Файл ответов',
  desc: 'Получение готового результата.',
  body: () => `
    ${note('Файл <code>autounattend.xml</code> обрабатывается автоматически при загрузке с установочного носителя.')}
    <div class="section-actions">
      <button type="button" class="btn primary" data-action="generate">Скачать XML</button>
      ${isHosted() ? '<button type="button" class="btn" data-action="inject-iso">Вшить в ISO…</button>' : ''}
      <button type="button" class="btn" data-action="preview">Предпросмотр</button>
      <button type="button" class="btn ghost" data-action="import">Импорт XML</button>
    </div>
  `
});

/* ================================ app logic ================================ */

function initState() {
  for (const key of Object.keys(state)) delete state[key];
  Object.assign(state, structuredClone(DEFAULTS));
  if (typeof state.ProcessorArchitecture === 'string') {
    state.ProcessorArchitecture = [state.ProcessorArchitecture];
  }
  if (!Array.isArray(state.ProcessorArchitecture) || state.ProcessorArchitecture.length === 0) {
    state.ProcessorArchitecture = ['amd64'];
  }
  ui.accounts = 2;
  for (const phase of Object.keys(ui.scripts)) ui.scripts[phase] = 1;
}

function evalWhen(expression) {
  return expression.split(';').every((part) => {
    const index = part.indexOf('=');
    const key = part.slice(0, index);
    const values = part.slice(index + 1).split('|');
    return values.includes(String(state[key]));
  });
}

function refresh() {
  for (const el of $$('[data-when]')) {
    el.hidden = !evalWhen(el.dataset.when);
  }
}

function renderAll() {
  $('#sections').innerHTML = SECTIONS.map((section, index) => `
    <section class="card" id="sec-${section.id}">
      <div class="card-head">
        <div class="badge">${index + 1}</div>
        <div>
          <h2>${section.title}</h2>
          ${section.desc ? `<p>${section.desc}</p>` : ''}
        </div>
      </div>
      <div class="card-body">${section.body()}</div>
    </section>
  `).join('');

  $('#nav').innerHTML = SECTIONS.map((section, index) =>
    `<a href="#sec-${section.id}"><span class="num">${String(index + 1).padStart(2, '0')}</span><span>${section.title}</span></a>`
  ).join('');

  refresh();
  observeNav();
  localizeGenerated();
}

let navObserver = null;
function observeNav() {
  if (navObserver) navObserver.disconnect();
  const links = new Map($$('#nav a').map((a) => [a.getAttribute('href').slice(1), a]));
  navObserver = new IntersectionObserver((entries) => {
    for (const entry of entries) {
      if (!entry.isIntersecting) continue;
      for (const a of $$('#nav a')) a.classList.remove('active');
      links.get(entry.target.id)?.classList.add('active');
    }
  }, { rootMargin: '-80px 0px -60% 0px', threshold: 0 });
  for (const section of $$('#sections .card')) navObserver.observe(section);
}

function highestIndex(prefix) {
  let max = -1;
  const pattern = new RegExp('^' + prefix + '(\\d+)$');
  for (const key of Object.keys(state)) {
    const match = key.match(pattern);
    if (match) max = Math.max(max, Number(match[1]));
  }
  return max;
}

function renderAccounts() {
  const block = $('#accounts-block');
  if (block) {
    block.innerHTML = accountsHtml();
    localizeNode(block);
  }
}

function renderScripts(phase) {
  const block = $('#scripts-' + phase);
  if (block) {
    block.innerHTML = scriptRowsHtml(phase);
    localizeNode(block);
  }
}

function shiftKeys(prefixes, from, count, defaults = {}) {
  for (let j = from; j < count - 1; j++) {
    for (const prefix of prefixes) {
      state[`${prefix}${j}`] = state[`${prefix}${j + 1}`] ?? (defaults[prefix] ?? '');
    }
  }
  for (const prefix of prefixes) delete state[`${prefix}${count - 1}`];
}

function handleAction(action, element) {
  switch (action) {
    case 'add-account':
      if (ui.accounts < 15) {
        state[`AccountGroup${ui.accounts}`] = state[`AccountGroup${ui.accounts}`] ?? 'Users';
        ui.accounts++;
        renderAccounts();
      }
      break;
    case 'remove-account': {
      const index = Number(element.dataset.index);
      shiftKeys(['AccountName', 'AccountDisplayName', 'AccountPassword', 'AccountGroup'], index, ui.accounts, { AccountGroup: 'Users' });
      ui.accounts = Math.max(1, ui.accounts - 1);
      renderAccounts();
      break;
    }
    case 'add-script': {
      const phase = element.dataset.phase;
      if (ui.scripts[phase] < 15) {
        state[`${phase}ScriptType${ui.scripts[phase]}`] = state[`${phase}ScriptType${ui.scripts[phase]}`] ?? 'Cmd';
        ui.scripts[phase]++;
        renderScripts(phase);
      }
      break;
    }
    case 'remove-script': {
      const phase = element.dataset.phase;
      const index = Number(element.dataset.index);
      shiftKeys([`${phase}Script`, `${phase}ScriptType`], index, ui.scripts[phase], { [`${phase}ScriptType`]: 'Cmd' });
      ui.scripts[phase] = Math.max(1, ui.scripts[phase] - 1);
      renderScripts(phase);
      break;
    }
    case 'select-bloatware':
    case 'clear-bloatware': {
      const checked = action === 'select-bloatware';
      for (const input of $$('#bloatware-grid input[type="checkbox"]')) {
        input.checked = checked;
        state[input.name] = checked;
      }
      break;
    }
    case 'generate':
      generate();
      break;
    case 'inject-iso':
      openIsoDialog('');
      break;
    case 'preview':
      preview();
      break;
    case 'import':
      $('#file-import').click();
      break;
  }
}

function applyLocaleDefaults(name) {
  const locale = (META.locales ?? []).find((item) => item.id === state[name]);
  if (!locale) return;
  const suffix = name === 'Locale' ? '' : name.slice(-1);
  const keyboardName = 'Keyboard' + suffix;
  if (locale.keyboard) {
    state[keyboardName] = locale.keyboard;
    const select = document.querySelector(`select[name="${keyboardName}"]`);
    if (select) select.value = locale.keyboard;
  }
  if (name === 'Locale' && locale.geoid) {
    state.GeoLocation = locale.geoid;
    const select = document.querySelector('select[name="GeoLocation"]');
    if (select) select.value = locale.geoid;
  }
}

function onFieldChange(event) {
  const element = event.target;
  if (!element.name) return;
  if (element.name === 'ProcessorArchitecture') {
    const set = new Set(state.ProcessorArchitecture ?? []);
    if (element.checked) set.add(element.value);
    else set.delete(element.value);
    state.ProcessorArchitecture = Array.from(set);
  } else if (element.type === 'checkbox') {
    state[element.name] = element.checked;
  } else {
    state[element.name] = element.value;
  }
  if (element.name === 'Locale' || element.name === 'Locale2' || element.name === 'Locale3') {
    applyLocaleDefaults(element.name);
  }
  refresh();
}

/* ------------------------------ import / presets ------------------------------ */

function replaceState(next) {
  for (const key of Object.keys(state)) delete state[key];
  Object.assign(state, next);
}

function importFromParams(params) {
  const next = structuredClone(DEFAULTS);
  for (const name of CHECKBOX_NAMES) next[name] = false;

  for (const key of Object.keys(next)) {
    if (/[0-9]+$/.test(key) && !params.has(key)) delete next[key];
  }

  for (const [key, value] of params.entries()) {
    if (key === 'ProcessorArchitecture') continue;
    next[key] = value;
  }

  const architectures = params.getAll('ProcessorArchitecture');
  next.ProcessorArchitecture = architectures.length ? architectures : ['amd64'];

  replaceState(next);

  const accountIndex = highestIndex('AccountName');
  ui.accounts = accountIndex >= 0 ? accountIndex + 1 : 2;
  for (const phase of Object.keys(ui.scripts)) {
    ui.scripts[phase] = Math.max(1, highestIndex(`${phase}Script`) + 1);
  }

  renderAll();
}

function applyPreset(name) {
  initState();
  if (name === 'minimal') {
    Object.assign(state, {
      LanguageMode: 'Interactive',
      UserAccountMode: 'Interactive',
      PasswordExpirationMode: 'Default',
      ExpressSettings: 'Interactive',
      KeepSensitiveFiles: true,
      AccountName0: '',
      AccountName1: '',
      AccountDisplayName0: '',
      AccountPassword0: '',
      AccountGroup0: 'Users'
    });
  } else if (name === 'localuser') {
    Object.assign(state, {
      LanguageMode: 'Interactive',
      PasswordExpirationMode: 'Default',
      ExpressSettings: 'Interactive',
      UserAccountMode: 'Unattended',
      AccountName0: 'Example',
      AccountName1: '',
      AccountDisplayName0: '',
      AccountPassword0: '',
      AccountGroup0: 'Administrators'
    });
  }
  renderAll();
  toast(name === 'default' ? 'Форма сброшена к значениям по умолчанию.' : 'Пресет применён.', 'ok');
}

/* ------------------------------ свои пресеты ------------------------------ */

const PRESETS_KEY = 'autoinstall.presets';
let customPresets = [];

function loadPresets() {
  try {
    const saved = JSON.parse(localStorage.getItem(PRESETS_KEY) || '[]');
    customPresets = Array.isArray(saved)
      ? saved.filter((item) => item && typeof item.name === 'string' && item.values && typeof item.values === 'object')
      : [];
  } catch {
    customPresets = [];
  }
}

function storePresets() {
  localStorage.setItem(PRESETS_KEY, JSON.stringify(customPresets));
}

function renderCustomPresets() {
  const c = CHROME[lang];
  const block = $('#custom-presets');
  if (block) {
    block.innerHTML = customPresets.map((preset, index) => `
      <div class="menu-row">
        <button type="button" class="menu-item" data-saved-preset="${index}">
          <span class="preset-title">${esc(preset.name)}</span>
          <small>${esc(preset.saved || '')}</small>
        </button>
        <button type="button" class="menu-del" data-delete-preset="${index}" title="${esc(c.presetDelete)}" aria-label="${esc(c.presetDelete)}">×</button>
      </div>`).join('');
  }

  const saveButton = $('#btn-save-preset');
  if (saveButton) {
    saveButton.innerHTML = `<span class="preset-title">${esc(c.presetSave)}</span> <small>${esc(c.presetSaveHint)}</small>`;
  }

  const separator = $('#presets-sep');
  if (separator) separator.hidden = customPresets.length === 0;
  const title = $('#preset-title');
  if (title) title.textContent = c.presetTitle;
  const nameLabel = $('#preset-name-label');
  if (nameLabel) nameLabel.textContent = c.presetNameLabel;
  const nameInput = $('#preset-name');
  if (nameInput) nameInput.placeholder = c.presetPlaceholder;
  const hint = $('#preset-hint');
  if (hint) hint.textContent = c.presetHint;
  const cancel = $('#btn-preset-cancel');
  if (cancel) cancel.textContent = c.presetCancel;
  const save = $('#btn-preset-save');
  if (save) save.textContent = c.presetSaveButton;
}

function applySavedValues(values) {
  for (const key of Object.keys(state)) delete state[key];
  Object.assign(state, structuredClone(values));
  if (typeof state.ProcessorArchitecture === 'string') {
    state.ProcessorArchitecture = [state.ProcessorArchitecture];
  }
  if (!Array.isArray(state.ProcessorArchitecture) || state.ProcessorArchitecture.length === 0) {
    state.ProcessorArchitecture = ['amd64'];
  }
  const accountIndex = highestIndex('AccountName');
  ui.accounts = accountIndex >= 0 ? accountIndex + 1 : 2;
  for (const phase of Object.keys(ui.scripts)) {
    ui.scripts[phase] = Math.max(1, highestIndex(`${phase}Script`) + 1);
  }
  renderAll();
}

function openPresetDialog() {
  const c = CHROME[lang];
  $('#preset-menu').hidden = true;
  $('#preset-name').value = '';
  $('#btn-preset-save').textContent = c.presetSaveButton;
  $('#preset-dialog').showModal();
  setTimeout(() => $('#preset-name').focus(), 40);
}

function saveCurrentPreset() {
  const c = CHROME[lang];
  const name = $('#preset-name').value.trim();
  if (!name) {
    toast(c.presetNameRequired, 'error');
    return;
  }

  const saved = new Date().toLocaleString(lang === 'en' ? 'en-GB' : 'ru-RU', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  });
  const values = structuredClone(state);
  const existing = customPresets.find((item) => item.name.toLowerCase() === name.toLowerCase());
  if (existing) {
    existing.values = values;
    existing.saved = saved;
  } else {
    customPresets.push({ name, saved, values });
  }

  storePresets();
  renderCustomPresets();
  $('#preset-dialog').close();
  toast(c.presetSaved + name, 'ok');
}

function applySavedPreset(index) {
  const c = CHROME[lang];
  const preset = customPresets[index];
  if (!preset) return;
  applySavedValues(preset.values);
  toast(c.presetApplied + preset.name, 'ok');
}

function deleteCustomPreset(index) {
  const c = CHROME[lang];
  const preset = customPresets[index];
  if (!preset) return;
  if (!window.confirm(c.presetConfirmDelete(preset.name))) return;
  customPresets.splice(index, 1);
  storePresets();
  renderCustomPresets();
  toast(c.presetDeleted + preset.name, 'ok');
}

async function importFile(file) {
  const text = await file.text();
  const comment = text.match(/<!--([\s\S]*?)-->/);
  // Свои файлы помечаются строкой autowinstapp:?<параметры>; старые файлы с
  // адресом сайта-образца тоже принимаем, чтобы импорт продолжал работать.
  const mark = comment && comment[1].match(/(?:autowinstapp:\?|https?:\/\/\S*?\/unattend-generator\/\?)\S+/);
  if (!mark) {
    toast('В файле не найдена отметка конфигурации.', 'error');
    return;
  }
  const query = mark[0].replace(/&amp;/g, '&');
  try {
    importFromParams(new URLSearchParams(query.slice(query.indexOf('?') + 1)));
  } catch {
    toast('Не удалось разобрать параметры конфигурации.', 'error');
    return;
  }
  toast('Настройки импортированы.', 'ok');
}

/* ------------------------------ URL / generation ------------------------------ */

function buildCommentUrl() {
  const params = new URLSearchParams();
  for (const element of $$('#form input, #form select, #form textarea')) {
    if (!element.name || element.disabled) continue;
    if (element.closest('[hidden]')) continue;
    if ((element.type === 'radio' || element.type === 'checkbox') && !element.checked) continue;
    let value;
    if (element.type === 'checkbox') value = element.name === 'ProcessorArchitecture' ? element.value : 'true';
    else value = element.value;
    if (value === '' && !/^Account/.test(element.name)) continue;
    params.append(element.name, value);
  }
  return 'autowinstapp:?' + params.toString().replaceAll('--', '%2D-');
}

function payload() {
  return JSON.stringify({ values: state, url: buildCommentUrl() });
}

function isHosted() {
  return Boolean(window.chrome?.webview?.postMessage);
}

async function saveAnswerFile() {
  const payload = { values: state, url: buildCommentUrl() };
  if (isHosted()) {
    showBusy(true);
    window.chrome.webview.postMessage({ type: 'save', lang, payload });
    return;
  }

  showBusy(true);
  try {
    const response = await fetch('/api/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
    if (!response.ok) {
      throw new Error(await readError(response));
    }
    const blob = await response.blob();
    const link = document.createElement('a');
    const objectUrl = URL.createObjectURL(blob);
    link.href = objectUrl;
    link.download = 'autounattend.xml';
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(objectUrl), 3000);
    toast('Файл сформирован и скачан.', 'ok');
  } catch (error) {
    toast('Не удалось создать файл: ' + error.message, 'error');
  } finally {
    showBusy(false);
  }
}

function generate() {
  return saveAnswerFile();
}

function snapshotPath() {
  return localStorage.getItem('autoinstall.snapshot.package') || '';
}

// Диалог решает, что попадёт в образ: файл ответов, снимок или оба.
function renderIsoDialog() {
  const c = CHROME[lang];
  const answer = $('#iso-answer');
  const snapshot = $('#iso-package');
  if (!answer || !snapshot) return;

  const path = snapshotPath();
  snapshot.disabled = !path;
  if (!path) snapshot.checked = false;
  $('#iso-package-hint').textContent = path || c.isoNoPackage;

  const note = $('#iso-note');
  if (answer.checked && snapshot.checked) note.textContent = c.isoNoteBoth;
  else if (answer.checked) note.textContent = c.isoNoteAnswer;
  else note.textContent = c.isoNotePackage;

  $('#btn-iso-build').disabled = !answer.checked && !snapshot.checked;
}

function openIsoDialog(mode) {
  if (!isHosted()) return;

  const path = snapshotPath();
  $('#iso-answer').checked = mode !== 'package';
  $('#iso-package').checked = Boolean(path) && mode !== 'answer';
  renderIsoDialog();
  $('#iso-dialog').showModal();
}

async function injectIso(contents) {
  if (!isHosted()) {
    return;
  }

  const withAnswer = contents !== 'package';
  const packagePath = contents === 'answer' ? '' : snapshotPath();
  if (!withAnswer && !packagePath) {
    toast(CHROME[lang].isoNoPackage);
    return;
  }

  if (packagePath) {
    try {
      const response = await fetch('/api/package/check', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path: packagePath })
      });
      const data = await response.json();
      if (!data.ok) {
        const detail = (data.items ?? []).find((item) => item.status === 'error')?.detail ?? '';
        toast((lang === 'en' ? 'The snapshot failed the check: ' : 'Пакет снимка не прошёл проверку: ') + detail, 'error');
        return;
      }
    } catch {
      // Если проверить не удалось, сборка сама откажется от битого пакета.
    }
  }

  showBusy(true);
  window.chrome.webview.postMessage({
    type: 'inject-iso',
    lang,
    answer: withAnswer,
    package: packagePath,
    payload: withAnswer ? { values: state, url: buildCommentUrl() } : null
  });
}

async function preview() {
  showBusy(true);
  try {
    const response = await fetch('/api/preview', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: payload()
    });
    const text = await response.text();
    if (!response.ok) {
      let message = `HTTP ${response.status}`;
      try { message = JSON.parse(text).error ?? message; } catch { }
      throw new Error(message);
    }
    $('#preview-xml').textContent = text;
    $('#preview-dialog').showModal();
  } catch (error) {
    toast('Не удалось построить предпросмотр: ' + error.message, 'error');
  } finally {
    showBusy(false);
  }
}

async function readError(response) {
  try {
    const data = await response.json();
    return data.error || `HTTP ${response.status}`;
  } catch {
    return `HTTP ${response.status}`;
  }
}

let toastTimer = null;
function toast(message, kind = '') {
  message = localizeMessage(message);
  const element = $('#toast');
  element.textContent = message;
  element.className = 'show ' + kind;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { element.className = ''; }, 4200);
}

function showBusy(value) {
  $('#busy').hidden = !value;
  $('#btn-generate').disabled = value;
}

/* ------------------------------ boot ------------------------------ */

function bindEvents() {
  const form = $('#form');
  form.addEventListener('submit', (event) => event.preventDefault());
  form.addEventListener('input', onFieldChange);
  form.addEventListener('change', onFieldChange);

  document.addEventListener('click', (event) => {
    const modeElement = event.target.closest('[data-mode]');
    if (modeElement) {
      event.preventDefault();
      showMode(modeElement.dataset.mode);
      return;
    }
    const actionElement = event.target.closest('[data-action]');
    if (actionElement) {
      event.preventDefault();
      handleAction(actionElement.dataset.action, actionElement);
      return;
    }
    const savedPreset = event.target.closest('[data-saved-preset]');
    if (savedPreset) {
      event.preventDefault();
      applySavedPreset(Number(savedPreset.dataset.savedPreset));
      $('#preset-menu').hidden = true;
      return;
    }
    const deletePresetElement = event.target.closest('[data-delete-preset]');
    if (deletePresetElement) {
      event.preventDefault();
      deleteCustomPreset(Number(deletePresetElement.dataset.deletePreset));
      return;
    }
    if (event.target.closest('#btn-save-preset')) {
      event.preventDefault();
      openPresetDialog();
      return;
    }
    const presetElement = event.target.closest('[data-preset]');
    if (presetElement) {
      event.preventDefault();
      applyPreset(presetElement.dataset.preset);
      $('#preset-menu').hidden = true;
      return;
    }
    if (!event.target.closest('.menu-wrap')) $('#preset-menu').hidden = true;
  });

  if (isHosted()) {
    window.chrome.webview.addEventListener('message', (event) => {
      const message = event.data;
      if (message?.type === 'save-result') {
        showBusy(false);
        if (message.ok) {
          toast(lang === 'en' ? 'File saved.' : 'Файл сохранён.', 'ok');
        } else if (message.cancelled) {
          toast(lang === 'en' ? 'Save cancelled.' : 'Сохранение отменено.');
        } else {
          toast((lang === 'en' ? 'Could not save the file: ' : 'Не удалось сохранить файл: ') + (message.error ?? ''), 'error');
        }
        return;
      }
      if (message?.type === 'inject-result') {
        showBusy(false);
        const bootName = message.boot === 'both' ? 'BIOS + UEFI' : message.boot === 'bios' ? 'BIOS' : 'UEFI';
        const what = message.contents === 'both'
          ? (lang === 'en' ? 'the answer file and the snapshot' : 'с файлом ответов и снимком')
          : message.contents === 'package'
            ? (lang === 'en' ? 'the snapshot' : 'со снимком')
            : (lang === 'en' ? 'the answer file' : 'с файлом ответов');
        if (message.ok) {
          toast(message.boot === 'none'
            ? (lang === 'en'
              ? `ISO image ${what} saved (no boot record).`
              : `ISO-образ ${what} сохранён (без загрузочной записи).`)
            : (lang === 'en'
              ? `ISO image ${what} saved (boot: ${bootName}).`
              : `ISO-образ ${what} сохранён (загрузка: ${bootName}).`), 'ok');
        } else if (message.cancelled) {
          toast(lang === 'en' ? 'ISO build cancelled.' : 'Сборка ISO отменена.');
        } else {
          toast((lang === 'en' ? 'Could not build the ISO image: ' : 'Не удалось собрать ISO: ') + (message.error ?? ''), 'error');
        }
      }
    });
  }

  $('#btn-theme').addEventListener('click', () => applyTheme(theme === 'dark' ? 'light' : 'dark'));
  $('#btn-home').addEventListener('click', () => showMode('home'));
  $('#package-chip').addEventListener('click', () => showMode('capture'));
  $('#lang-switch').addEventListener('click', (event) => {
    const button = event.target.closest('[data-lang]');
    if (button) setLanguage(button.dataset.lang);
  });
  $('#btn-generate').addEventListener('click', generate);
  $('#btn-preview').addEventListener('click', preview);
  $('#btn-inject').addEventListener('click', () => openIsoDialog(''));
  $('#btn-import').addEventListener('click', () => $('#file-import').click());
  $('#file-import').addEventListener('change', async (event) => {
    const file = event.target.files?.[0];
    if (file) await importFile(file);
    event.target.value = '';
  });

  $('#btn-presets').addEventListener('click', () => {
    $('#preset-menu').hidden = !$('#preset-menu').hidden;
  });

  $('#btn-close-preview').addEventListener('click', () => $('#preview-dialog').close());
  $('#btn-copy-preview').addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText($('#preview-xml').textContent);
      toast('XML скопирован в буфер обмена.', 'ok');
    } catch {
      toast('Не удалось скопировать XML.', 'error');
    }
  });

  $('#preview-dialog').addEventListener('click', (event) => {
    if (event.target === $('#preview-dialog')) $('#preview-dialog').close();
  });

  $('#btn-preset-cancel').addEventListener('click', () => $('#preset-dialog').close());
  $('#btn-preset-save').addEventListener('click', saveCurrentPreset);
  $('#preset-name').addEventListener('keydown', (event) => {
    if (event.key === 'Enter') {
      event.preventDefault();
      saveCurrentPreset();
    }
  });
  $('#preset-dialog').addEventListener('click', (event) => {
    if (event.target === $('#preset-dialog')) $('#preset-dialog').close();
  });

  $('#btn-iso-cancel').addEventListener('click', () => $('#iso-dialog').close());
  $('#iso-dialog').addEventListener('change', renderIsoDialog);
  $('#iso-dialog').addEventListener('click', (event) => {
    if (event.target === $('#iso-dialog')) $('#iso-dialog').close();
  });
  $('#btn-iso-build').addEventListener('click', () => {
    const withAnswer = $('#iso-answer').checked;
    const withPackage = $('#iso-package').checked;
    $('#iso-dialog').close();
    if (!withAnswer && !withPackage) return;
    injectIso(withAnswer && withPackage ? 'both' : withAnswer ? 'answer' : 'package');
  });
}

async function init() {
  try {
    const [defaults, meta] = await Promise.all([
      fetch('/api/defaults').then((r) => {
        if (!r.ok) throw new Error('HTTP ' + r.status);
        return r.json();
      }),
      fetch('/api/meta').then((r) => {
        if (!r.ok) throw new Error('HTTP ' + r.status);
        return r.json();
      })
    ]);
    DEFAULTS = defaults;
    META = meta;
    lang = localStorage.getItem('autoinstall.lang') === 'en' ? 'en' : 'ru';
    theme = localStorage.getItem('autoinstall.theme') ||
      (window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
    document.documentElement.lang = lang;
    loadPresets();
    applyChrome();
    initState();
    renderAll();
    bindEvents();
    renderHome();
    const requested = new URLSearchParams(location.search).get('mode');
    showMode(VIEWS[requested] ? requested : 'home');
    if (location.hash) {
      document.getElementById(location.hash.slice(1))?.scrollIntoView();
    }
  } catch (error) {
    $('#sections').innerHTML = `<div class="card"><div class="card-body"><b>Не удалось загрузить приложение.</b><p>${esc(error.message)}</p><p>Перезапустите Autowinstapp.exe.</p></div></div>`;
  }
}

/* ------------------------------ modes & home ------------------------------ */

const VIEWS = {
  home: '#view-home',
  answer: '#view-answer',
  capture: '#view-capture'
};

function renderHome() {
  const c = CHROME[lang];
  $('#home-title').textContent = c.homeTitle;
  $('#home-lead').textContent = c.homeLead;
  $('#home-hint').textContent = c.homeHint;
  const cards = [
    ['answer', '1', c.cardAnswerTitle, c.cardAnswerDesc, c.cardAnswerOut],
    ['capture', '2', c.cardCaptureTitle, c.cardCaptureDesc, c.cardCaptureOut]
  ];
  $('#home-cards').innerHTML = cards.map(([mode, number, title, desc, out]) => `
    <button type="button" class="home-card" data-mode="${mode}">
      <span class="num">${number}</span>
      <h2>${esc(title)}</h2>
      <p>${esc(desc)}</p>
      <span class="out">${esc(out)}</span>
    </button>`).join('');
}

function updatePackageChip() {
  const chip = $('#package-chip');
  if (!chip) return;
  const path = localStorage.getItem('autoinstall.snapshot.package') || '';
  if (!path) {
    chip.hidden = true;
    return;
  }
  const name = path.split(/[\\/]/).filter(Boolean).pop() || path;
  chip.textContent = (lang === 'en' ? 'Snapshot: ' : 'Снимок: ') + name;
  chip.hidden = false;
  chip.title = path;
}

function showMode(mode) {
  const target = VIEWS[mode] ? mode : 'home';
  for (const [name, selector] of Object.entries(VIEWS)) {
    const element = $(selector);
    if (element) element.hidden = name !== target;
  }
  $('#modes').hidden = target === 'home';
  $('#btn-home').hidden = target === 'home';
  $('#answer-actions').hidden = target !== 'answer';
  for (const button of $$('#modes [data-mode]')) {
    const active = button.dataset.mode === target;
    button.classList.toggle('active', active);
    button.setAttribute('aria-pressed', String(active));
  }
  if (target === 'capture') window.Snapshot?.show();
  updatePackageChip();
  window.scrollTo(0, 0);
  localStorage.setItem('autoinstall.mode', target);
}

init();



