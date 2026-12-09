'use strict';

/* =====================================================================
   Режимы «Снимок» и «Развернуть».
   Снимок собирает только программы, которые ставятся через winget, и
   только сторонние пакеты драйверов: то, что нельзя восстановить
   автоматически, не попадает в список.
   ===================================================================== */

(function () {
  const TEXT = {
    ru: {
      steps: 'Шаги',
      note: 'Снимок хранится локально. В интернет ничего не отправляется.',
      apps: 'Программы',
      appsDesc: 'Autowinstapp берёт список программ из winget — те, что можно поставить одной командой на чистой системе.',
      foot: 'На основе winget (MIT). Данные читаются с этой машины.',
      start: 'Сканировать',
      scanning: 'Читаем список установленных программ… (не дольше минуты)',
      rescan: 'Сканировать заново',
      selected: (n, total) => `Выбрано ${n} из ${total}`,
      selectAll: 'Выбрать все',
      clear: 'Снять все',
      search: 'Поиск по названию или идентификатору',
      name: 'Программа',
      id: 'Идентификатор',
      version: 'Версия',
      source: 'Источник',
      empty: 'Программ, установленных через winget, не найдено.',
      noMatch: 'Ничего не найдено по этому запросу.',
      wingetMissing: 'winget не найден. Установите «App Installer» и повторите сканирование.',
      failed: 'Не удалось прочитать список программ',
      retry: 'Повторить',
      copy: 'Копировать',
      copied: 'Команда скопирована.',
      pickFile: 'Выбрать файл списка…',
      manualLead: 'Выполните эту команду в PowerShell и нажмите «Повторить» — файл найдётся сам.',
      manualCommand: 'winget export -o "$env:TEMP\\winget.json" --include-versions',
      manualHint: 'Файл читается локально, никуда не отправляется.',
      next: 'Дальше: данные программ, драйверы и параметры Windows.',
      driverName: 'Драйвер',
      drivers: 'Драйверы',
      driversDesc: 'Сторонние пакеты драйверов, установленные в системе. Драйверы Microsoft в список не попадают.',
      driversStart: 'Найти драйверы',
      driversScanning: 'Ищем установленные драйверы…',
      driversEmpty: 'Сторонних драйверов не найдено.',
      driversFailed: 'Не удалось получить список драйверов',
      driversRescan: 'Найти заново',
      driversSearch: 'Поиск по названию, классу или издателю',
      driversNote: 'Драйверы ставятся только на подходящее оборудование, лишние просто пропускаются.',
      class: 'Класс',
      provider: 'Издатель',
      date: 'Дата',
      devices: 'Устройств',
      restoreHint: 'Сначала сделайте снимок текущей системы, затем его можно будет приложить к установке.',
      save: 'Сохранить снимок',
      saveDesc: 'Записывает выбранные программы и драйверы в папку пакета, чтобы потом собрать установку.',
      saveName: 'Имя пакета',
      folder: 'Папка',
      chooseFolder: 'Выбрать папку…',
      saveButton: 'Сохранить пакет',
      reveal: 'Показать в папке',
      revealFailed: 'Не удалось открыть папку',
      progressData: 'Копируем папки данных',
      progressExtras: 'Копируем шрифты и оформление',
      progressDrivers: 'Выгружаем драйверы',
      progressWrite: 'Записываем пакет',
      progressDone: 'Готово',
      saved: 'Пакет сохранён',
      saveFailed: 'Не удалось сохранить пакет',
      noFolder: 'Сначала выберите папку.',
      hostOnly: 'Сохранение пакета доступно в приложении Autowinstapp.',
      selection: (a, d) => `В пакет войдёт: ${a} программ, ${d} драйверов`,
      saveNote: 'Кроме выбранного в пакет попадают личные данные: ключи Wi-Fi, переменные среды, шрифты, курсоры, тема и обои.',
      exported: (n) => `Драйверов выгружено: ${n}`,
      pkgTitle: 'Пакет снимка',
      pkgDesc: 'Проверка, сборка ISO и переносимый набор',
      packageMissing: 'Снимок не найден: ',
      libraryTitle: 'Снимки на диске',
      libraryHint: 'Пакеты из папок, куда вы сохраняли снимки, и из папки текущего пакета. По всему диску поиск не идёт.',
      libraryEmpty: 'В этих папках снимков нет. Сохраните новый на шаге 5.',
      libraryScanning: 'Ищем снимки…',
      libraryRefresh: 'Обновить',
      libraryFailed: 'Не удалось прочитать список снимков',
      pick: 'Выбрать',
      drop: 'Удалить',
      current: 'текущий',
      broken: 'повреждён',
      pkgCreated: 'создан',
      pkgMachine: 'система',
      pkgApps: (n) => `${n} ${plural(n, 'программа', 'программы', 'программ')}`,
      pkgDrivers: (n) => `${n} ${plural(n, 'драйвер', 'драйвера', 'драйверов')}`,
      pkgData: (n) => `${n} ${plural(n, 'папка данных', 'папки данных', 'папок данных')}`,
      check: 'Проверить снимок',
      checking: 'Проверяем пакет…',
      checkOk: 'Пакет готов к применению.',
      checkIssues: (e, w) => `Ошибок: ${e}, предупреждений: ${w}.`,
      openPackage: 'Открыть другой пакет…',
      forget: 'Забыть снимок',
      forgotten: 'Снимок отвязан от приложения: ',
      forgotNote: '«Забыть снимок» убирает его из приложения, папка пакета остаётся на диске. «Удалить пакет» стирает папку с диска — отменить это нельзя.',
      remove: 'Удалить пакет…',
      removeConfirm: (name) => `Удалить пакет «${name}» с диска? Отменить это нельзя.`,
      removed: 'Пакет удалён.',
      removeFailed: 'Не удалось удалить пакет',
      buildIso: 'Вшить в ISO…',
      bundle: 'Сохранить набор',
      bundleSaved: 'Набор сохранён: ',
      bundleFailed: 'Не удалось сохранить набор',
      restoreNext: 'Дальше: сборка ISO или переносимый набор — следующий шаг.',
      data: 'Данные программ',
      dataDesc: 'Папки выбранных программ в профиле пользователя: настройки, профили, лицензии.',
      dataFind: 'Найти папки данных',
      dataRescan: 'Найти заново',
      dataScanning: 'Ищем папки программ…',
      dataNoApps: 'Сначала выберите программы на шаге 1.',
      dataEmpty: 'Папки не найдены',
      dataFailed: 'Не удалось найти папки',
      dataNote: 'Копируются только отмеченные папки. Кэши исключаются при сборке.',
      dataTotal: (folders, size) => `Папок: ${folders} · ${size}`,
      size: 'Размер',
      roaming: 'Roaming',
      local: 'Local',
      settings: 'Настройки Windows',
      settingsDesc: 'Оставлено то, чего нет в файле ответов: компактный вид, чат, рекламный идентификатор и телеметрия. Обои переносятся файлом.',
      settingsScan: 'Прочитать настройки',
      settingsRescan: 'Прочитать заново',
      settingsScanning: 'Читаем параметры…',
      settingsFailed: 'Не удалось прочитать настройки',
      settingsNote: 'Уровень телеметрии применяется с правами администратора.',
      category: 'Категория',
      parameter: 'Параметр',
      value: 'Значение',
      pkgSettings: (n) => `${n} ${plural(n, 'параметр', 'параметра', 'параметров')}`,
      pkgWallpaper: 'Обои',
      extrasTitle: 'Дополнительно',
      extrasFonts: (n) => `шрифты: ${n}`,
      extrasSounds: (n) => `звуки: ${n}`,
      extrasTasks: (n) => `задачи: ${n}`,
      extrasServices: (n) => `службы: ${n}`,
      extrasEnv: (n) => `переменные: ${n}`,
      extrasWifi: (n) => `Wi-Fi: ${n}`,
      extrasTheme: 'тема',
      extrasCursors: 'курсоры',
      extrasAvatar: 'аватар',
      extrasLockScreen: 'экран блокировки',
      extrasPower: 'питание',
    },
    en: {
      steps: 'Steps',
      note: 'The snapshot is stored locally. Nothing is sent to the internet.',
      apps: 'Programs',
      appsDesc: 'Autowinstapp reads the program list from winget — the ones that can be installed with a single command on a clean system.',
      foot: 'Based on winget (MIT). Data is read from this machine.',
      start: 'Scan',
      scanning: 'Reading the list of installed programs… (up to a minute)',
      rescan: 'Scan again',
      selected: (n, total) => `Selected ${n} of ${total}`,
      selectAll: 'Select all',
      clear: 'Clear all',
      search: 'Search by name or identifier',
      name: 'Program',
      id: 'Identifier',
      version: 'Version',
      source: 'Source',
      empty: 'No programs installed via winget were found.',
      noMatch: 'Nothing matches this query.',
      wingetMissing: 'winget was not found. Install “App Installer” and scan again.',
      failed: 'Could not read the program list',
      retry: 'Retry',
      copy: 'Copy',
      copied: 'Command copied.',
      pickFile: 'Choose the list file…',
      manualLead: 'Run this command in PowerShell and press Retry — the file will be found automatically.',
      manualCommand: 'winget export -o "$env:TEMP\\winget.json" --include-versions',
      manualHint: 'The file is read locally and is not sent anywhere.',
      next: 'Next: program data, drivers and Windows preferences.',
      driverName: 'Driver',
      drivers: 'Drivers',
      driversDesc: 'Third-party driver packages installed on this system. Microsoft drivers are not listed.',
      driversStart: 'Find drivers',
      driversScanning: 'Looking for installed drivers…',
      driversEmpty: 'No third-party drivers were found.',
      driversFailed: 'Could not read the driver list',
      driversRescan: 'Scan again',
      driversSearch: 'Search by name, class or provider',
      driversNote: 'Drivers are installed only on matching hardware; the rest are simply skipped.',
      class: 'Class',
      provider: 'Provider',
      date: 'Date',
      devices: 'Devices',
      restoreHint: 'Take a snapshot of this system first, then you can attach it to a setup.',
      save: 'Save snapshot',
      saveDesc: 'Writes the selected programs and drivers into a package folder so a setup can be built later.',
      saveName: 'Package name',
      folder: 'Folder',
      chooseFolder: 'Choose folder…',
      saveButton: 'Save package',
      reveal: 'Show in folder',
      revealFailed: 'Could not open the folder',
      progressData: 'Copying program data',
      progressExtras: 'Copying fonts and appearance',
      progressDrivers: 'Exporting drivers',
      progressWrite: 'Writing the package',
      progressDone: 'Done',
      saved: 'Package saved',
      saveFailed: 'Could not save the package',
      noFolder: 'Choose a folder first.',
      hostOnly: 'Saving a package is available in the Autowinstapp window.',
      selection: (a, d) => `The package will include ${a} programs and ${d} drivers`,
      saveNote: 'Besides the selection, the package contains personal data: Wi-Fi keys, environment variables, fonts, cursors, the theme and the wallpaper.',
      exported: (n) => `Drivers exported: ${n}`,
      pkgTitle: 'Snapshot package',
      pkgDesc: 'Check, ISO build and a portable bundle',
      packageMissing: 'Snapshot not found: ',
      libraryTitle: 'Snapshots on disk',
      libraryHint: 'Packages from the folders you saved snapshots to and from the current package folder. The whole disk is not scanned.',
      libraryEmpty: 'No snapshots in these folders. Save a new one in step 5.',
      libraryScanning: 'Looking for snapshots…',
      libraryRefresh: 'Refresh',
      libraryFailed: 'Could not read the snapshot list',
      pick: 'Use',
      drop: 'Delete',
      current: 'current',
      broken: 'damaged',
      pkgCreated: 'created',
      pkgMachine: 'system',
      pkgApps: (n) => `${n} ${n === 1 ? 'program' : 'programs'}`,
      pkgDrivers: (n) => `${n} ${n === 1 ? 'driver' : 'drivers'}`,
      pkgData: (n) => `${n} ${n === 1 ? 'data folder' : 'data folders'}`,
      check: 'Check the snapshot',
      checking: 'Checking the package…',
      checkOk: 'The package is ready to use.',
      checkIssues: (e, w) => `Errors: ${e}, warnings: ${w}.`,
      openPackage: 'Open another package…',
      forget: 'Forget the snapshot',
      forgotten: 'Snapshot detached from the app: ',
      forgotNote: '“Forget the snapshot” removes it from the app and keeps the package folder on disk. “Delete the package” erases the folder — this cannot be undone.',
      remove: 'Delete the package…',
      removeConfirm: (name) => `Delete the package “${name}” from disk? This cannot be undone.`,
      removed: 'Package deleted.',
      removeFailed: 'Could not delete the package',
      buildIso: 'Inject into ISO…',
      bundle: 'Save the bundle',
      bundleSaved: 'Bundle saved: ',
      bundleFailed: 'Could not save the bundle',
      restoreNext: 'Next: ISO build or a portable bundle — the next step.',
      data: 'Program data',
      dataDesc: 'Folders of the selected programs in the user profile: settings, profiles, licenses.',
      dataFind: 'Find data folders',
      dataRescan: 'Scan again',
      dataScanning: 'Looking for program folders…',
      dataNoApps: 'Select programs in step 1 first.',
      dataEmpty: 'No folders found',
      dataFailed: 'Could not find folders',
      dataNote: 'Only the checked folders are copied. Caches are excluded at build time.',
      dataTotal: (folders, size) => `Folders: ${folders} · ${size}`,
      size: 'Size',
      roaming: 'Roaming',
      local: 'Local',
      settings: 'Windows settings',
      settingsDesc: 'Only what the answer file cannot set: compact view, Chat, advertising ID and telemetry. The wallpaper is transferred as a file.',
      settingsScan: 'Read settings',
      settingsRescan: 'Read again',
      settingsScanning: 'Reading settings…',
      settingsFailed: 'Could not read settings',
      settingsNote: 'The telemetry level is applied with administrator rights.',
      category: 'Category',
      parameter: 'Setting',
      value: 'Value',
      pkgSettings: (n) => `${n} ${n === 1 ? 'setting' : 'settings'}`,
      pkgWallpaper: 'Wallpaper',
      extrasTitle: 'Extras',
      extrasFonts: (n) => `fonts: ${n}`,
      extrasSounds: (n) => `sounds: ${n}`,
      extrasTasks: (n) => `tasks: ${n}`,
      extrasServices: (n) => `services: ${n}`,
      extrasEnv: (n) => `variables: ${n}`,
      extrasWifi: (n) => `Wi-Fi: ${n}`,
      extrasTheme: 'theme',
      extrasCursors: 'cursors',
      extrasAvatar: 'account picture',
      extrasLockScreen: 'lock screen',
      extrasPower: 'power',
    }
  };

  const t = (key, ...args) => {
    const text = (TEXT[lang] ?? TEXT.ru)[key];
    return typeof text === 'function' ? text(...args) : text ?? key;
  };

  function load(key) {
    try {
      const saved = JSON.parse(localStorage.getItem('autoinstall.snapshot.' + key) || '[]');
      return Array.isArray(saved) ? saved : [];
    } catch {
      return [];
    }
  }

  function save(key, values) {
    localStorage.setItem('autoinstall.snapshot.' + key, JSON.stringify(Array.from(values)));
  }

  const apps = { items: [], scanned: false, scanning: false, error: null, filter: '', selected: new Set(load('apps')) };
  const drivers = { items: [], scanned: false, scanning: false, error: null, filter: '', selected: new Set(load('drivers')) };
  const data = { items: [], scanned: false, scanning: false, error: null, selected: new Set(load('data')) };
  const settings = { items: [], scanned: false, scanning: false, error: null, selected: new Set(load('settings')) };

  const pkg = {
    folder: localStorage.getItem('autoinstall.snapshot.folder') || '',
    name: localStorage.getItem('autoinstall.snapshot.name') || '',
    path: localStorage.getItem('autoinstall.snapshot.package') || '',
    manifest: null,
    checks: null,
    checking: false,
    saving: false,
    error: null
  };

  // Папки, куда сохраняли снимки: по ним строится список пакетов на диске.
  const library = { items: [], folders: readFolders(), loading: false, error: null };

  function readFolders() {
    try {
      const saved = JSON.parse(localStorage.getItem('autoinstall.snapshot.folders') || '[]');
      return Array.isArray(saved) ? saved.filter((item) => typeof item === 'string') : [];
    } catch {
      return [];
    }
  }

  function rememberFolder(path) {
    const folder = String(path || '').replace(/[\\/][^\\/]+$/, '');
    if (!folder) return;
    if (!library.folders.some((item) => item.toLowerCase() === folder.toLowerCase())) {
      library.folders.unshift(folder);
    }
    library.folders = library.folders.slice(0, 6);
    localStorage.setItem('autoinstall.snapshot.folders', JSON.stringify(library.folders));
  }

  // Классы устройств приходят из WMI в верхнем регистре и без пояснений.
  const CLASSES = {
    AUDIOPROCESSINGOBJECT: { ru: 'Обработка звука', en: 'Audio processing' },
    DISPLAY: { ru: 'Видео', en: 'Display' },
    MEDIA: { ru: 'Звук и медиа', en: 'Sound and media' },
    NET: { ru: 'Сеть', en: 'Network' },
    SCSIADAPTER: { ru: 'Диски', en: 'Storage' },
    BLUETOOTH: { ru: 'Bluetooth', en: 'Bluetooth' },
    USB: { ru: 'USB', en: 'USB' },
    HIDCLASS: { ru: 'Устройства ввода', en: 'Input devices' },
    KEYBOARD: { ru: 'Клавиатура', en: 'Keyboard' },
    MOUSE: { ru: 'Мышь', en: 'Mouse' },
    PRINTER: { ru: 'Принтеры', en: 'Printers' },
    SECURITYDEVICES: { ru: 'Безопасность', en: 'Security' },
    SYSTEM: { ru: 'Система', en: 'System' },
    IMAGE: { ru: 'Изображения', en: 'Imaging' },
    CAMERA: { ru: 'Камеры', en: 'Cameras' },
    MONITOR: { ru: 'Монитор', en: 'Monitor' },
    FIRMWARE: { ru: 'Прошивки', en: 'Firmware' },
    PROCESSOR: { ru: 'Процессор', en: 'Processor' }
  };

  function classLabel(value) {
    const entry = CLASSES[String(value ?? '').toUpperCase()];
    return entry ? entry[lang] ?? entry.en : String(value ?? '');
  }

  /* ------------------------------ разметка ------------------------------ */

  function card(number, title, description, body, id) {
    return `<section class="card"${id ? ` id="${id}"` : ''}>
      <div class="card-head">
        <div class="badge">${number}</div>
        <div><h2>${esc(title)}</h2>${description ? `<p>${esc(description)}</p>` : ''}</div>
      </div>
      <div class="card-body">${body}</div>
    </section>`;
  }

  function spinnerBody(text) {
    return `<div class="scan-state"><div class="spinner"></div><span>${esc(text)}</span></div>`;
  }

  function appsBody() {
    if (apps.scanning) return spinnerBody(t('scanning'));

    if (apps.error) {
      return `<div class="note warn">
          <b>${esc(t('failed'))}</b>
          <p>${esc(apps.error)}</p>
        </div>
        <div class="manual">
          <p>${esc(t('manualLead'))}</p>
          <div class="command">
            <code>${esc(t('manualCommand'))}</code>
            <button type="button" class="btn ghost" data-sa="copy">${esc(t('copy'))}</button>
          </div>
          <p class="hint">${esc(t('manualHint'))}</p>
        </div>
        <div class="toolbar">
          <button type="button" class="btn primary" data-sa="pick">${esc(t('pickFile'))}</button>
          <button type="button" class="btn ghost" data-sa="scan">${esc(t('retry'))}</button>
        </div>`;
    }

    if (!apps.scanned) {
      return `<div class="toolbar"><button type="button" class="btn primary" data-sa="scan">${esc(t('start'))}</button></div>`;
    }

    if (apps.items.length === 0) {
      return `<div class="note"><p>${esc(t('empty'))}</p></div>
        <div class="toolbar"><button type="button" class="btn" data-sa="scan">${esc(t('rescan'))}</button></div>`;
    }

    const rows = apps.items.map((app) => `
      <tr data-row="${esc(app.id)}">
        <td class="pick"><input type="checkbox" data-app-id="${esc(app.id)}" ${apps.selected.has(app.id) ? 'checked' : ''} aria-label="${esc(app.name)}"></td>
        <td>${esc(app.name)}</td>
        <td class="id">${esc(app.id)}</td>
        <td class="ver">${esc(app.version)}</td>
        <td class="src">${esc(app.source)}</td>
      </tr>`).join('');

    return `<div class="toolbar">
        <input type="search" id="sa-search" class="search" placeholder="${esc(t('search'))}" value="${esc(apps.filter)}">
        <span class="count" id="sa-count"></span>
        <button type="button" class="btn ghost" data-sa="select-all">${esc(t('selectAll'))}</button>
        <button type="button" class="btn ghost" data-sa="clear">${esc(t('clear'))}</button>
        <button type="button" class="btn ghost" data-sa="scan">${esc(t('rescan'))}</button>
      </div>
      <div class="table-wrap">
        <table class="app-table">
          <thead><tr><th class="pick"></th><th>${esc(t('name'))}</th><th>${esc(t('id'))}</th><th>${esc(t('version'))}</th><th>${esc(t('source'))}</th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
      <p class="hint">${esc(t('next'))}</p>`;
  }

  function driversBody() {
    if (drivers.scanning) return spinnerBody(t('driversScanning'));

    if (drivers.error) {
      return `<div class="note warn"><b>${esc(t('driversFailed'))}</b><p>${esc(drivers.error)}</p></div>
        <div class="toolbar"><button type="button" class="btn" data-sd="scan">${esc(t('retry'))}</button></div>`;
    }

    if (!drivers.scanned) {
      return `<div class="toolbar"><button type="button" class="btn primary" data-sd="scan">${esc(t('driversStart'))}</button></div>`;
    }

    if (drivers.items.length === 0) {
      return `<div class="note"><p>${esc(t('driversEmpty'))}</p></div>
        <div class="toolbar"><button type="button" class="btn" data-sd="scan">${esc(t('driversRescan'))}</button></div>`;
    }

    const rows = drivers.items.map((driver) => `
      <tr data-driver-row="${esc(driver.inf)}">
        <td class="pick"><input type="checkbox" data-driver="${esc(driver.inf)}" ${drivers.selected.has(driver.inf) ? 'checked' : ''} aria-label="${esc(driver.name)}"></td>
        <td>${esc(driver.name)}<span class="id">${esc(driver.inf)}</span></td>
        <td>${esc(classLabel(driver.class))}</td>
        <td>${esc(driver.provider)}</td>
        <td class="ver">${esc(driver.version)}</td>
        <td class="ver">${esc(driver.date)}</td>
        <td class="num">${driver.devices}</td>
      </tr>`).join('');

    return `<div class="toolbar">
        <input type="search" id="sd-search" class="search" placeholder="${esc(t('driversSearch'))}" value="${esc(drivers.filter)}">
        <span class="count" id="sd-count"></span>
        <button type="button" class="btn ghost" data-sd="select-all">${esc(t('selectAll'))}</button>
        <button type="button" class="btn ghost" data-sd="clear">${esc(t('clear'))}</button>
        <button type="button" class="btn ghost" data-sd="scan">${esc(t('driversRescan'))}</button>
      </div>
      <div class="table-wrap">
        <table class="app-table">
          <thead><tr><th class="pick"></th><th>${esc(t('driverName'))}</th><th>${esc(t('class'))}</th><th>${esc(t('provider'))}</th><th>${esc(t('version'))}</th><th>${esc(t('date'))}</th><th class="num">${esc(t('devices'))}</th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
      <p class="hint">${esc(t('driversNote'))}</p>`;
  }

  function plural(count, one, few, many) {
    const mod10 = count % 10;
    const mod100 = count % 100;
    if (mod10 === 1 && mod100 !== 11) return one;
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return few;
    return many;
  }

  function sizeLabel(bytes) {    if (!bytes) return '0';
    const units = ['Б', 'КБ', 'МБ', 'ГБ', 'ТБ'];
    let value = bytes;
    let index = 0;
    while (value >= 1024 && index < units.length - 1) {
      value /= 1024;
      index++;
    }
    return `${value < 10 ? value.toFixed(1) : Math.round(value)} ${units[index]}`;
  }

  function dataBody() {
    const chosen = apps.items.filter((item) => apps.selected.has(item.id));
    if (chosen.length === 0) {
      return `<div class="note"><p>${esc(t('dataNoApps'))}</p></div>`;
    }

    if (data.scanning) return spinnerBody(t('dataScanning'));

    if (data.error) {
      return `<div class="note warn"><b>${esc(t('dataFailed'))}</b><p>${esc(data.error)}</p></div>
        <div class="toolbar"><button type="button" class="btn" data-sf="scan">${esc(t('retry'))}</button></div>`;
    }

    if (!data.scanned) {
      return `<div class="toolbar"><button type="button" class="btn primary" data-sf="scan">${esc(t('dataFind'))}</button></div>`;
    }

    const rows = [];
    for (const entry of data.items) {
      if (entry.folders.length === 0) {
        rows.push(`<tr><td class="pick"></td><td>${esc(entry.appName)}</td><td class="id">${esc(t('dataEmpty'))}</td><td class="num">—</td></tr>`);
        continue;
      }
      for (const folder of entry.folders) {
        rows.push(`<tr>
          <td class="pick"><input type="checkbox" data-folder="${esc(folder.path)}" ${data.selected.has(folder.path) ? 'checked' : ''} aria-label="${esc(folder.path)}"></td>
          <td>${esc(entry.appName)}</td>
          <td>${esc(folder.path)}<span class="id">${esc(folder.kind === 'roaming' ? t('roaming') : t('local'))}</span></td>
          <td class="num">${folder.truncated ? '≥ ' : ''}${sizeLabel(folder.sizeBytes)}</td>
        </tr>`);
      }
    }

    return `<div class="toolbar">
        <span class="count" id="sf-count"></span>
        <button type="button" class="btn ghost" data-sf="select-all">${esc(t('selectAll'))}</button>
        <button type="button" class="btn ghost" data-sf="clear">${esc(t('clear'))}</button>
        <button type="button" class="btn ghost" data-sf="scan">${esc(t('dataRescan'))}</button>
      </div>
      <div class="table-wrap">
        <table class="app-table">
          <thead><tr><th class="pick"></th><th>${esc(t('name'))}</th><th>${esc(t('folder'))}</th><th class="num">${esc(t('size'))}</th></tr></thead>
          <tbody>${rows.join('')}</tbody>
        </table>
      </div>
      <p class="hint">${esc(t('dataNote'))}</p>`;
  }

  function settingsBody() {
    if (settings.scanning) return spinnerBody(t('settingsScanning'));

    if (settings.error) {
      return `<div class="note warn"><b>${esc(t('settingsFailed'))}</b><p>${esc(settings.error)}</p></div>
        <div class="toolbar"><button type="button" class="btn" data-sc="scan">${esc(t('retry'))}</button></div>`;
    }

    if (!settings.scanned) {
      return `<div class="toolbar"><button type="button" class="btn primary" data-sc="scan">${esc(t('settingsScan'))}</button></div>`;
    }

    const rows = settings.items.map((item) => `
      <tr>
        <td class="pick"><input type="checkbox" data-setting="${esc(item.id)}" ${settings.selected.has(item.id) ? 'checked' : ''} aria-label="${esc(item.title)}"></td>
        <td>${esc(item.category)}</td>
        <td>${esc(item.title)}</td>
        <td>${esc(item.display)}</td>
      </tr>`).join('');

    return `<div class="toolbar">
        <span class="count" id="sc-count"></span>
        <button type="button" class="btn ghost" data-sc="select-all">${esc(t('selectAll'))}</button>
        <button type="button" class="btn ghost" data-sc="clear">${esc(t('clear'))}</button>
        <button type="button" class="btn ghost" data-sc="scan">${esc(t('settingsRescan'))}</button>
      </div>
      <div class="table-wrap">
        <table class="app-table">
          <thead><tr><th class="pick"></th><th>${esc(t('category'))}</th><th>${esc(t('parameter'))}</th><th>${esc(t('value'))}</th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
      <p class="hint">${esc(t('settingsNote'))}</p>`;
  }

  function applySettingsCount() {
    const element = $('#sc-count');
    if (element) element.textContent = t('selected', settings.selected.size, settings.items.length);
  }

  function applyDataCount() {    const element = $('#sf-count');
    if (!element) return;
    let bytes = 0;
    for (const entry of data.items) {
      for (const folder of entry.folders) {
        if (data.selected.has(folder.path)) bytes += folder.sizeBytes;
      }
    }
    element.textContent = t('dataTotal', data.selected.size, sizeLabel(bytes));
  }

  function saveBody() {
    if (!isHosted()) {
      return `<div class="note"><p>${esc(t('hostOnly'))}</p></div>`;
    }

    const chosenApps = apps.items.filter((item) => apps.selected.has(item.id)).length;
    const chosenDrivers = drivers.items.filter((item) => drivers.selected.has(item.inf)).length;
    return `<div class="toolbar">
        <label class="grow"><span class="mini">${esc(t('saveName'))}</span>
          <input type="text" id="pkg-name" value="${esc(pkg.name)}" placeholder="my-pc">
        </label>
      </div>
      <div class="toolbar">
        <span class="chip" title="${esc(pkg.folder)}">${esc(t('folder'))}: <b>${esc(pkg.folder || '—')}</b></span>
        <button type="button" class="btn ghost" data-sp="choose">${esc(t('chooseFolder'))}</button>
      </div>
      <p class="hint">${esc(t('selection', chosenApps, chosenDrivers))}</p>
      <p class="hint">${esc(t('saveNote'))}</p>
      <div class="toolbar">
        <button type="button" class="btn primary" data-sp="save" ${pkg.saving ? 'disabled' : ''}>${esc(t('saveButton'))}</button>
        ${pkg.path ? `<button type="button" class="btn ghost" data-sp="reveal">${esc(t('reveal'))}</button>` : ''}
      </div>
      <div class="save-progress" id="save-progress" ${pkg.saving ? '' : 'hidden'}>
        <div class="bar"><i></i></div>
        <span class="stage"></span>
      </div>`;
  }

  function extrasLine(extras) {
    if (!extras) return '';
    const parts = [];
    if (extras.fonts) parts.push(t('extrasFonts', extras.fonts));
    if (extras.cursors) parts.push(t('extrasCursors'));
    if (extras.sounds) parts.push(t('extrasSounds', extras.sounds));
    if (extras.theme) parts.push(t('extrasTheme'));
    if (extras.avatar) parts.push(t('extrasAvatar'));
    if (extras.lockScreen) parts.push(t('extrasLockScreen'));
    if (extras.tasks) parts.push(t('extrasTasks', extras.tasks));
    if (extras.services) parts.push(t('extrasServices', extras.services));
    if (extras.env) parts.push(t('extrasEnv', extras.env));
    if (extras.wifi) parts.push(t('extrasWifi', extras.wifi));
    if (extras.power) parts.push(t('extrasPower'));
    return parts.length ? `${t('extrasTitle')}: ${parts.join(' · ')}` : '';
  }

  function restoreBody() {
    return attachedBody() + libraryBody();
  }

  function attachedBody() {
    if (!pkg.path) {
      return `<p class="hint">${esc(t('restoreHint'))}</p>`;
    }

    const open = `<div class="toolbar">
        <button type="button" class="btn ghost" data-sp="open">${esc(t('openPackage'))}</button>
      </div>`;

    if (!pkg.manifest) {
      return `<div class="note warn"><b>${esc(t('saveFailed'))}</b><p>${esc(pkg.error || pkg.path)}</p></div>${open}`;
    }

    const manifest = pkg.manifest;
    const checks = pkg.checks
      ? `<ul class="checks">${pkg.checks.items.map((item) =>
          `<li class="${esc(item.status)}"><b>${esc(item.title)}</b><small>${esc(item.detail)}</small></li>`).join('')}</ul>`
      : '';
    const summary = pkg.checks
      ? (pkg.checks.errors === 0 ? t('checkOk') : t('checkIssues', pkg.checks.errors, pkg.checks.warnings))
      : t('restoreNext');
    const extras = extrasLine(manifest.extras);

    return `<div class="pkg-card">
        <div class="pkg-title">${esc(manifest.name)}</div>
        <div class="pkg-meta">${esc(t('pkgCreated'))} ${esc(manifest.createdAt)} · ${esc(t('pkgMachine'))}: ${esc(manifest.machine)} · Windows ${esc(manifest.windows)}</div>
        <div class="pkg-counters"><span>${esc(t('pkgApps', manifest.apps.length))}</span><span>${esc(t('pkgDrivers', manifest.drivers.length))}</span>${manifest.data?.length ? `<span>${esc(t('pkgData', manifest.data.length))}</span>` : ''}${manifest.settings?.length ? `<span>${esc(t('pkgSettings', manifest.settings.length))}</span>` : ''}</div>
        ${manifest.wallpaper ? `<div class="pkg-meta">${esc(t('pkgWallpaper'))}: ${esc(manifest.wallpaper.fileName)}</div>` : ''}
        ${extras ? `<div class="pkg-meta">${esc(extras)}</div>` : ''}
        <div class="pkg-path">${esc(pkg.path)}</div>
      </div>
      ${checks}
      <p class="hint">${esc(summary)}</p>
      <div class="toolbar">
        <button type="button" class="btn primary" data-sp="check" ${pkg.checking ? 'disabled' : ''}>${esc(pkg.checking ? t('checking') : t('check'))}</button>
        <button type="button" class="btn" data-sp="iso">${esc(t('buildIso'))}</button>
        <button type="button" class="btn" data-sp="bundle">${esc(t('bundle'))}</button>
        <button type="button" class="btn ghost" data-sp="open">${esc(t('openPackage'))}</button>
        <button type="button" class="btn ghost" data-sp="forget">${esc(t('forget'))}</button>
        <button type="button" class="btn ghost" data-sp="remove">${esc(t('remove'))}</button>
      </div>
      <p class="hint">${esc(t('forgotNote'))}</p>`;
  }

  function libraryBody() {
    const header = `<div class="toolbar">
        <b>${esc(t('libraryTitle'))}</b>
        <span class="count"></span>
        <button type="button" class="btn ghost" data-sp="library">${esc(t('libraryRefresh'))}</button>
      </div>`;

    if (library.loading) return `<div class="library">${header}${spinnerBody(t('libraryScanning'))}</div>`;

    if (library.error) {
      return `<div class="library">${header}
        <div class="note warn"><b>${esc(t('libraryFailed'))}</b><p>${esc(library.error)}</p></div>
      </div>`;
    }

    if (library.items.length === 0) {
      return `<div class="library">${header}<p class="hint">${esc(t('libraryEmpty'))}</p></div>`;
    }

    const rows = library.items.map((item) => {
      const active = pkg.path && item.path.toLowerCase() === pkg.path.toLowerCase();
      const mark = !item.ok ? ` <span class="id">${esc(t('broken'))}</span>`
        : active ? ` <span class="id">${esc(t('current'))}</span>` : '';
      return `<tr>
        <td>${esc(item.name)}${mark}<span class="id">${esc(item.path)}</span></td>
        <td>${esc(item.createdAt || '—')}</td>
        <td class="num">${item.apps}</td>
        <td class="num">${sizeLabel(item.sizeBytes)}</td>
        <td class="num">
          <button type="button" class="btn ghost" data-sp="pick" data-path="${esc(item.path)}">${esc(t('pick'))}</button>
          <button type="button" class="btn ghost" data-sp="drop" data-path="${esc(item.path)}">${esc(t('drop'))}</button>
        </td>
      </tr>`;
    }).join('');

    return `<div class="library">${header}
      <div class="table-wrap">
        <table class="app-table">
          <thead><tr><th>${esc(t('pkgTitle'))}</th><th>${esc(t('pkgCreated'))}</th><th class="num">${esc(t('apps'))}</th><th class="num">${esc(t('size'))}</th><th></th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
      <p class="hint">${esc(t('libraryHint'))}</p>
    </div>`;
  }

  function renderCapture() {
    $('#capture-side-title').textContent = t('steps');
    $('#capture-note').textContent = t('note');
    $('#capture-foot').textContent = t('foot');
    $('#capture-nav').innerHTML =
      `<a href="#capture-apps" class="active"><span class="num">01</span><span>${esc(t('apps'))}</span></a>` +
      `<a href="#capture-drivers"><span class="num">02</span><span>${esc(t('drivers'))}</span></a>` +
      `<a href="#capture-data"><span class="num">03</span><span>${esc(t('data'))}</span></a>` +
      `<a href="#capture-settings"><span class="num">04</span><span>${esc(t('settings'))}</span></a>` +
      `<a href="#capture-save"><span class="num">05</span><span>${esc(t('save'))}</span></a>` +
      `<a href="#capture-package"><span class="num">06</span><span>${esc(t('pkgTitle'))}</span></a>`;
    $('#capture-steps').innerHTML =
      card('1', t('apps'), t('appsDesc'), appsBody(), 'capture-apps') +
      card('2', t('drivers'), t('driversDesc'), driversBody(), 'capture-drivers') +
      card('3', t('data'), t('dataDesc'), dataBody(), 'capture-data') +
      card('4', t('settings'), t('settingsDesc'), settingsBody(), 'capture-settings') +
      card('5', t('save'), t('saveDesc'), saveBody(), 'capture-save') +
      card('6', t('pkgTitle'), t('pkgDesc'), restoreBody(), 'capture-package');
    applyAppFilter();
    applyDriverFilter();
    applyDataCount();
    applySettingsCount();
  }

  /* ------------------------------ поведение ------------------------------ */

  function applyFilter(state, container, counterId, rowSelector, counter) {
    const query = state.filter.trim().toLowerCase();
    let visible = 0;
    for (const row of $$(`${container} ${rowSelector}`)) {
      const match = !query || row.textContent.toLowerCase().includes(query);
      row.hidden = !match;
      if (match) visible++;
    }
    const element = $(counterId);
    if (element) element.textContent = counter();
    return visible;
  }

  function applyAppFilter() {
    applyFilter(apps, '#capture-apps', '#sa-count', 'tr[data-row]',
      () => t('selected', apps.selected.size, apps.items.length));
  }

  function applyDriverFilter() {
    applyFilter(drivers, '#capture-drivers', '#sd-count', 'tr[data-driver-row]',
      () => t('selected', drivers.selected.size, drivers.items.length));
  }

  async function scanApps() {
    apps.scanning = true;
    apps.error = null;
    renderCapture();
    try {
      const response = await fetch('/api/scan/apps');
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const data = await response.json();
      apps.error = data.error ?? null;
      apps.items = Array.isArray(data.apps) ? data.apps : [];
      apps.scanned = true;
      prune(apps);
    } catch (error) {
      apps.error = error.message;
      apps.items = [];
      apps.scanned = true;
    } finally {
      apps.scanning = false;
      renderCapture();
    }
  }

  async function scanDrivers() {
    drivers.scanning = true;
    drivers.error = null;
    renderCapture();
    try {
      const response = await fetch('/api/scan/drivers');
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const data = await response.json();
      drivers.error = data.ok === false ? data.error ?? 'Ошибка' : null;
      drivers.items = Array.isArray(data.drivers) ? data.drivers : [];
      drivers.scanned = true;
      prune(drivers, 'inf');
    } catch (error) {
      drivers.error = error.message;
      drivers.items = [];
      drivers.scanned = true;
    } finally {
      drivers.scanning = false;
      renderCapture();
    }
  }

  function prune(state, key = 'id') {
    const known = new Set(state.items.map((item) => item[key]));
    for (const value of Array.from(state.selected)) {
      if (!known.has(value)) state.selected.delete(value);
    }
    save(state === apps ? 'apps' : 'drivers', state.selected);
  }

  async function importWingetFile(file) {
    apps.scanning = true;
    apps.error = null;
    renderCapture();
    try {
      const text = await file.text();
      const response = await fetch('/api/scan/apps/parse', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: text
      });
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const data = await response.json();
      apps.error = data.error ?? null;
      apps.items = Array.isArray(data.apps) ? data.apps : [];
      apps.scanned = true;
      prune(apps);
    } catch (error) {
      apps.error = error.message;
      apps.items = [];
      apps.scanned = true;
    } finally {
      apps.scanning = false;
      renderCapture();
    }
  }

  async function buildBundle(folder) {
    pkg.checking = true;
    renderCapture();
    try {
      const response = await fetch('/api/package/bundle', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path: pkg.path, folder, name: pkg.manifest?.name || 'snapshot' })
      });
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'HTTP ' + response.status);
      toast(t('bundleSaved') + data.path, 'ok');
    } catch (error) {
      toast(t('bundleFailed') + ': ' + error.message, 'error');
    } finally {
      pkg.checking = false;
      renderCapture();
    }
  }

  function forgetPackage(silent) {
    const name = pkg.manifest?.name || pkg.path;
    pkg.path = '';
    pkg.manifest = null;
    pkg.checks = null;
    pkg.error = null;
    localStorage.removeItem('autoinstall.snapshot.package');
    updatePackageChip();
    renderCapture();
    if (!silent) toast(t('forgotten') + name);
  }

  async function loadLibrary() {
    const folders = Array.from(new Set([
      ...library.folders,
      pkg.folder,
      pkg.path ? pkg.path.replace(/[\\/][^\\/]+$/, '') : ''
    ].filter(Boolean)));
    if (folders.length === 0) {
      library.items = [];
      library.error = null;
      renderCapture();
      return;
    }

    library.loading = true;
    library.error = null;
    renderCapture();
    try {
      const response = await fetch('/api/package/list', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ folders })
      });
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'HTTP ' + response.status);
      library.items = Array.isArray(data.packages) ? data.packages : [];
    } catch (error) {
      library.error = error.message;
      library.items = [];
    } finally {
      library.loading = false;
      renderCapture();
    }
  }

  async function pickPackage(path) {
    if (!path) return;
    pkg.path = path;
    pkg.manifest = null;
    pkg.checks = null;
    pkg.error = null;
    localStorage.setItem('autoinstall.snapshot.package', path);
    rememberFolder(path);
    updatePackageChip();
    await loadPackage();
    renderCapture();
    loadLibrary();
  }

  async function deletePackage(path) {
    if (!path) return;
    const known = library.items.find((item) => item.path.toLowerCase() === path.toLowerCase());
    const name = known?.name || path;
    if (!confirm(t('removeConfirm', name))) return;

    try {
      const response = await fetch('/api/package/delete', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path })
      });
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'HTTP ' + response.status);

      if (pkg.path && pkg.path.toLowerCase() === path.toLowerCase()) {
        forgetPackage(true);
      }
      toast(t('removed'), 'ok');
      await loadLibrary();
    } catch (error) {
      toast(t('removeFailed') + ': ' + error.message, 'error');
    }
  }

  function removePackage() {
    return deletePackage(pkg.path);
  }

  function chooseFolder(purpose) {
    if (!isHosted()) {
      toast(t('hostOnly'));
      return;
    }
    window.__folderPurpose = purpose;
    window.chrome.webview.postMessage({ type: 'choose-folder', lang, purpose });
  }

  async function scanData() {
    const chosen = apps.items.filter((item) => apps.selected.has(item.id));
    if (chosen.length === 0) {
      toast(t('dataNoApps'));
      return;
    }

    data.scanning = true;
    data.error = null;
    renderCapture();
    try {
      const response = await fetch('/api/scan/data', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ apps: chosen.map(({ id, name }) => ({ id, name })) })
      });
      const payload = await response.json();
      if (payload.ok === false) throw new Error(payload.error || 'Ошибка');
      data.items = Array.isArray(payload.apps) ? payload.apps : [];
      data.scanned = true;

      const known = new Set(data.items.flatMap((item) => item.folders.map((folder) => folder.path)));
      for (const path of Array.from(data.selected)) {
        if (!known.has(path)) data.selected.delete(path);
      }
      for (const item of data.items) {
        for (const folder of item.folders) {
          if (folder.suggested) data.selected.add(folder.path);
        }
      }
      save('data', data.selected);
    } catch (error) {
      data.error = error.message;
      data.items = [];
      data.scanned = true;
    } finally {
      data.scanning = false;
      renderCapture();
    }
  }

  async function scanSettings() {
    settings.scanning = true;
    settings.error = null;
    renderCapture();
    try {
      const response = await fetch('/api/scan/settings');
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const payload = await response.json();
      if (payload.ok === false) throw new Error(payload.error || 'Ошибка');
      const first = !settings.scanned;
      settings.items = Array.isArray(payload.items) ? payload.items : [];
      settings.scanned = true;
      if (first) {
        for (const item of settings.items) settings.selected.add(item.id);
        save('settings', settings.selected);
      } else {
        const known = new Set(settings.items.map((item) => item.id));
        for (const id of Array.from(settings.selected)) {
          if (!known.has(id)) settings.selected.delete(id);
        }
        save('settings', settings.selected);
      }
    } catch (error) {
      settings.error = error.message;
      settings.items = [];
      settings.scanned = true;
    } finally {
      settings.scanning = false;
      renderCapture();
    }
  }

  async function savePackage() {
    if (!pkg.folder) {
      toast(t('noFolder'));
      return;
    }

    pkg.saving = true;
    renderCapture();
    startProgress();
    try {
      const body = {
        folder: pkg.folder,
        name: pkg.name || 'snapshot',
        apps: apps.items.filter((item) => apps.selected.has(item.id))
          .map(({ id, name, version }) => ({ id, name, version })),
        drivers: drivers.items.filter((item) => drivers.selected.has(item.inf))
          .map(({ inf, name, provider, version, class: kind }) => ({ inf, name, provider, version, class: kind })),
        data: data.items.flatMap((entry) => entry.folders
          .filter((folder) => data.selected.has(folder.path))
          .map((folder) => ({
            appId: entry.appId,
            appName: entry.appName,
            path: folder.path,
            kind: folder.kind
          }))),
        settings: Array.from(settings.selected)
      };
      const response = await fetch('/api/package/save', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
      });
      const result = await response.json();
      if (!response.ok) throw new Error(result.error || 'HTTP ' + response.status);

      pkg.path = result.path;
      localStorage.setItem('autoinstall.snapshot.package', pkg.path);
      rememberFolder(pkg.path);
      pkg.checks = null;
      const parts = [t('saved') + ': ' + result.path];
      if (result.exported) parts.push(t('exported', result.exported));
      if (result.warning) parts.push(result.warning);
      toast(parts.join(' · '), result.warning ? '' : 'ok');
      await loadPackage();
      loadLibrary();
    } catch (error) {
      pkg.error = error.message;
      toast(t('saveFailed') + ': ' + error.message, 'error');
    } finally {
      stopProgress();
      pkg.saving = false;
      renderCapture();
    }
  }

  let progressTimer = null;

  function progressLabel(progress) {
    const stages = {
      data: 'progressData',
      extras: 'progressExtras',
      drivers: 'progressDrivers',
      write: 'progressWrite',
      done: 'progressDone'
    };
    return t(stages[progress.stage] || 'progressWrite');
  }

  function drawProgress(progress) {
    const box = $('#save-progress');
    if (!box) return;
    box.hidden = false;
    const percent = Math.max(0, Math.min(100, Number(progress.percent) || 0));
    box.querySelector('.bar i').style.width = percent + '%';
    box.querySelector('.stage').textContent = percent >= 100
      ? t('progressDone')
      : progressLabel(progress) + ' · ' + percent + '%';
  }

  async function pollProgress() {
    try {
      const response = await fetch('/api/package/progress');
      if (!response.ok) return;
      const progress = await response.json();
      // Ответ от прошлого сохранения (running=false) не должен всплывать на новый запуск.
      if (progress.running) drawProgress(progress);
    } catch {
      // Индикатор вспомогательный: сбой опроса не должен мешать сохранению.
    }
  }

  function startProgress() {
    stopProgress();
    const box = $('#save-progress');
    if (box) {
      box.hidden = false;
      box.querySelector('.bar i').style.width = '0%';
      box.querySelector('.stage').textContent = t('progressData');
    }
    pollProgress();
    progressTimer = setInterval(pollProgress, 400);
  }

  function stopProgress() {
    if (progressTimer) clearInterval(progressTimer);
    progressTimer = null;
    const box = $('#save-progress');
    if (box) box.hidden = true;
  }

  async function revealPackage() {
    if (!pkg.path) return;
    try {
      const response = await fetch('/api/package/reveal', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path: pkg.path })
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.error || 'HTTP ' + response.status);
    } catch (error) {
      toast(t('revealFailed') + ': ' + error.message, 'error');
    }
  }

  async function loadPackage() {
    if (!pkg.path) return;
    try {
      const response = await fetch('/api/package/open', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path: pkg.path })
      });
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'HTTP ' + response.status);
      pkg.manifest = data;
      pkg.error = null;
      rememberFolder(pkg.path);
    } catch (error) {
      // Пакета по сохранённому пути больше нет: забываем путь, иначе шаг
      // «Пакет снимка» навсегда остаётся красной карточкой ошибки.
      toast(t('packageMissing') + pkg.path, 'error');
      pkg.manifest = null;
      pkg.error = null;
      pkg.path = '';
      localStorage.removeItem('autoinstall.snapshot.package');
      updatePackageChip();
    }
  }

  async function checkPackage() {
    pkg.checking = true;
    renderCapture();
    try {
      const response = await fetch('/api/package/check', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ path: pkg.path })
      });
      pkg.checks = await response.json();
      pkg.error = null;
    } catch (error) {
      pkg.error = error.message;
    } finally {
      pkg.checking = false;
      renderCapture();
    }
  }

  function bind() {
    const steps = $('#capture-steps');
    if (steps && !steps.dataset.bound) {
      steps.dataset.bound = '1';

      steps.addEventListener('click', (event) => {
        const appAction = event.target.closest('[data-sa]')?.dataset.sa;
        const driverAction = event.target.closest('[data-sd]')?.dataset.sd;
        const dataAction = event.target.closest('[data-sf]')?.dataset.sf;
        const settingsAction = event.target.closest('[data-sc]')?.dataset.sc;
        if (appAction === 'scan') scanApps();
        if (appAction === 'pick') $('#file-winget').click();
        if (appAction === 'copy') {
          navigator.clipboard.writeText(t('manualCommand'))
            .then(() => toast(t('copied'), 'ok'))
            .catch(() => toast(t('manualCommand')));
        }
        if (appAction === 'select-all') {
          for (const item of apps.items) apps.selected.add(item.id);
          save('apps', apps.selected);
          renderCapture();
        }
        if (appAction === 'clear') {
          apps.selected.clear();
          save('apps', apps.selected);
          renderCapture();
        }
        if (driverAction === 'scan') scanDrivers();
        if (driverAction === 'select-all') {
          for (const item of drivers.items) drivers.selected.add(item.inf);
          save('drivers', drivers.selected);
          renderCapture();
        }
        if (driverAction === 'clear') {
          drivers.selected.clear();
          save('drivers', drivers.selected);
          renderCapture();
        }
        if (dataAction === 'scan') scanData();
        if (dataAction === 'select-all') {
          for (const item of data.items) {
            for (const folder of item.folders) data.selected.add(folder.path);
          }
          save('data', data.selected);
          renderCapture();
        }
        if (dataAction === 'clear') {
          data.selected.clear();
          save('data', data.selected);
          renderCapture();
        }
        if (settingsAction === 'scan') scanSettings();
        if (settingsAction === 'select-all') {
          for (const item of settings.items) settings.selected.add(item.id);
          save('settings', settings.selected);
          renderCapture();
        }
        if (settingsAction === 'clear') {
          settings.selected.clear();
          save('settings', settings.selected);
          renderCapture();
        }
      });

      steps.addEventListener('change', (event) => {
        const appId = event.target.dataset?.appId;
        if (appId) {
          if (event.target.checked) apps.selected.add(appId);
          else apps.selected.delete(appId);
          save('apps', apps.selected);
          applyAppFilter();
          // Шаг «Данные программ» зависит от выбранных программ: обновляем его,
          // иначе там остаётся подсказка «сначала выберите программы».
          const dataBodyElement = document.querySelector('#capture-data .card-body');
          if (dataBodyElement) dataBodyElement.innerHTML = dataBody();
        }

        const inf = event.target.dataset?.driver;
        if (inf) {
          if (event.target.checked) drivers.selected.add(inf);
          else drivers.selected.delete(inf);
          save('drivers', drivers.selected);
          applyDriverFilter();
        }

        const folderPath = event.target.dataset?.folder;
        if (folderPath) {
          if (event.target.checked) data.selected.add(folderPath);
          else data.selected.delete(folderPath);
          save('data', data.selected);
          applyDataCount();
        }

        const settingId = event.target.dataset?.setting;
        if (settingId) {
          if (event.target.checked) settings.selected.add(settingId);
          else settings.selected.delete(settingId);
          save('settings', settings.selected);
          applySettingsCount();
        }
      });

      steps.addEventListener('input', (event) => {
        if (event.target.id === 'sa-search') {
          apps.filter = event.target.value;
          applyAppFilter();
        }
        if (event.target.id === 'sd-search') {
          drivers.filter = event.target.value;
          applyDriverFilter();
        }
      });
    }

    const picker = $('#file-winget');
    if (picker && !picker.dataset.bound) {
      picker.dataset.bound = '1';
      picker.addEventListener('change', async (event) => {
        const file = event.target.files?.[0];
        event.target.value = '';
        if (file) await importWingetFile(file);
      });
    }

    if (!document.body.dataset.spBound) {
      document.body.dataset.spBound = '1';
      document.addEventListener('click', (event) => {
        const element = event.target.closest('[data-sp]');
        const action = element?.dataset.sp;
        if (!action) return;
        if (action === 'choose') chooseFolder('package');
        if (action === 'open') chooseFolder('package-open');
        if (action === 'save') savePackage();
        if (action === 'reveal') revealPackage();
        if (action === 'check') checkPackage();
        if (action === 'forget') forgetPackage();
        if (action === 'remove') removePackage();
        if (action === 'iso') openIsoDialog('package');
        if (action === 'bundle') chooseFolder('bundle');
        if (action === 'library') loadLibrary();
        if (action === 'pick') pickPackage(element.dataset.path);
        if (action === 'drop') deletePackage(element.dataset.path);
      });
      document.addEventListener('input', (event) => {
        if (event.target.id === 'pkg-name') {
          pkg.name = event.target.value;
          localStorage.setItem('autoinstall.snapshot.name', pkg.name);
        }
      });
    }

    if (isHosted() && !window.__folderListener) {
      window.__folderListener = true;
      window.chrome.webview.addEventListener('message', (event) => {
        const message = event.data;
        if (message?.type !== 'folder-result') return;
        const purpose = window.__folderPurpose;
        window.__folderPurpose = null;
        if (!message.ok || !message.path) {
          if (message.error) toast(message.error, 'error');
          return;
        }

        if (purpose === 'package-open') {
          pkg.path = message.path;
          localStorage.setItem('autoinstall.snapshot.package', pkg.path);
          pkg.checks = null;
          loadPackage().then(renderCapture);
          return;
        }

        if (purpose === 'bundle') {
          buildBundle(message.path);
          return;
        }

        pkg.folder = message.path;
        localStorage.setItem('autoinstall.snapshot.folder', pkg.folder);
        renderCapture();
      });
    }
  }

  window.Snapshot = {
    show() {
      bind();
      renderCapture();
      pkg.path = localStorage.getItem('autoinstall.snapshot.package') || pkg.path;
      if (pkg.path && !pkg.manifest) loadPackage().then(renderCapture);
      loadLibrary();
      if (!apps.scanned && !apps.scanning) scanApps();
      if (!drivers.scanned && !drivers.scanning) scanDrivers();
      if (!settings.scanned && !settings.scanning) scanSettings();
    },
    render() {
      bind();
      if ($('#view-capture')?.hidden === false) renderCapture();
    }
  };
})();













