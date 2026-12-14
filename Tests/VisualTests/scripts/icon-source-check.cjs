const fs = require('node:fs');
const path = require('node:path');
const { createRequire } = require('node:module');

const nativeRoot = path.resolve(__dirname, '../../..');
const repositoryRoot = path.resolve(nativeRoot, '..');
const webRoot = path.join(repositoryRoot, 'WebApp');
const webRequire = createRequire(path.join(webRoot, 'package.json'));
const iconsPath = path.join(nativeRoot, 'App', 'Assets', 'Icons', 'Icons.json');

// Keep each Native key tied to the exact Iconify module used by the WebApp.
// Keys whose function has no WebApp counterpart are called out separately below.
const mappings = {
	Song: 'material-symbols/music-note',
	Album: 'material-symbols/album',
	Playlist: 'material-symbols/queue-music',
	Favorite: 'material-symbols/favorite',
	HomeActive: 'material-symbols/home-rounded',
	Music: 'material-symbols/cloud-upload-outline-rounded',
	MusicActive: 'material-symbols/cloud-upload-rounded',
	LibraryActive: 'material-symbols/library-music-rounded',
	Heart: 'material-symbols/favorite-outline-rounded',
	HeartActive: 'material-symbols/favorite-rounded',
	LikeFilled: 'material-symbols/favorite',
	User: 'material-symbols/person-outline-rounded',
	Search: 'material-symbols/search',
	SearchOutlined: 'ant-design/search-outlined',
	Bell: 'material-symbols/notifications-outline-rounded',
	Notification: 'material-symbols/notifications-outline-rounded',
	ChevronDown: 'material-symbols/expand-more',
	ChevronRight: 'material-symbols/chevron-right-rounded',
	ChevronRightOutlined: 'ant-design/right-outlined',
	Play: 'material-symbols/play-arrow',
	PlayOutlined: 'ant-design/caret-right-outlined',
	Pause: 'material-symbols/pause-rounded',
	Previous: 'material-symbols/skip-previous-rounded',
	Next: 'material-symbols/skip-next-rounded',
	Shuffle: 'material-symbols/shuffle-rounded',
	Repeat: 'material-symbols/repeat-rounded',
	Volume: 'material-symbols/volume-up',
	VolumeDown: 'material-symbols/volume-down-rounded',
	VolumeOff: 'material-symbols/volume-off-rounded',
	Queue: 'material-symbols/queue-music',
	QueueAdd: 'material-symbols/playlist-add',
	QueuePlayNext: 'material-symbols/format-list-bulleted-add',
	Monitor: 'material-symbols/desktop-windows-outline-rounded',
	Close: 'material-symbols/close-rounded',
	ClosePlain: 'material-symbols/close',
	CloseOutlined: 'ant-design/close-outlined',
	Plus: 'material-symbols/add',
	PlusRounded: 'material-symbols/add-rounded',
	PlusOutlined: 'ant-design/plus-outlined',
	Edit: 'material-symbols/edit-outline-rounded',
	Trash: 'material-symbols/delete-outline-rounded',
	TrashOutlined: 'ant-design/delete-outlined',
	UploadCloud: 'ant-design/cloud-upload-outlined',
	UploadCloudRounded: 'material-symbols/cloud-upload-outline-rounded',
	Logout: 'material-symbols/logout-rounded',
	Upload: 'material-symbols/upload-rounded',
	Check: 'material-symbols/check-rounded',
	Settings: 'material-symbols/settings-outline-rounded',
	Sun: 'material-symbols/light-mode-outline-rounded',
	Moon: 'material-symbols/dark-mode-outline-rounded',
	Refresh: 'material-symbols/refresh-rounded',
	SidebarCollapse: 'material-symbols/left-panel-close-rounded',
	SidebarExpand: 'material-symbols/left-panel-open-rounded',
	MusicNoteRounded: 'material-symbols/music-note-rounded',
	AlbumRounded: 'material-symbols/album-rounded',
	PlaylistsRounded: 'material-symbols/queue-music-rounded',
	Administration: 'material-symbols/admin-panel-settings-rounded',
	Group: 'material-symbols/group-rounded',
	History: 'material-symbols/history-rounded',
	ArrowBack: 'material-symbols/arrow-back-rounded',
	Dashboard: 'material-symbols/dashboard-rounded',
	DeviceComputer: 'material-symbols/computer-outline-rounded',
	DeviceEqualizer: 'material-symbols/graphic-eq-rounded',
	DevicePhone: 'material-symbols/phone-android-outline-rounded',
	DeviceWeb: 'material-symbols/language',
	ListBulleted: 'material-symbols/format-list-bulleted-rounded',
	MenuBook: 'material-symbols/menu-book-rounded',
	ShareAltOutlined: 'ant-design/share-alt-outlined'
};

const webOnlyImports = new Set([
	'material-symbols/dashboard-rounded', 'material-symbols/computer-outline-rounded', 'material-symbols/graphic-eq-rounded', 'material-symbols/phone-android-outline-rounded', 'material-symbols/language', 'material-symbols/format-list-bulleted-rounded', 'material-symbols/menu-book-rounded', 'ant-design/share-alt-outlined',
	'material-symbols/left-panel-close-rounded', 'material-symbols/left-panel-open-rounded', 'material-symbols/music-note-rounded', 'material-symbols/album-rounded', 'material-symbols/queue-music-rounded', 'material-symbols/admin-panel-settings-rounded', 'material-symbols/group-rounded', 'material-symbols/history-rounded', 'material-symbols/arrow-back-rounded',
	'material-symbols/music-note', 'material-symbols/album', 'material-symbols/queue-music',
	'material-symbols/favorite', 'material-symbols/home-rounded',

	'material-symbols/cloud-upload-outline-rounded', 'material-symbols/cloud-upload-rounded',

	'material-symbols/library-music-rounded',
	'material-symbols/favorite-outline-rounded', 'material-symbols/favorite-rounded',
	'material-symbols/person-outline-rounded', 'material-symbols/search',
	'material-symbols/notifications-outline-rounded', 'material-symbols/expand-more',
	'material-symbols/chevron-right-rounded', 'material-symbols/play-arrow', 'material-symbols/pause-rounded',
	'material-symbols/skip-previous-rounded', 'material-symbols/skip-next-rounded',
	'material-symbols/shuffle-rounded', 'material-symbols/repeat-rounded', 'material-symbols/volume-up',
	'material-symbols/volume-down-rounded', 'material-symbols/volume-off-rounded',
	'material-symbols/desktop-windows-outline-rounded', 'material-symbols/close-rounded',
	'material-symbols/close', 'material-symbols/add', 'material-symbols/add-rounded',
	'material-symbols/edit-outline-rounded', 'material-symbols/delete-outline-rounded',
	'material-symbols/logout-rounded', 'material-symbols/playlist-add',
	'material-symbols/format-list-bulleted-add', 'material-symbols/playlist-play',
	'material-symbols/chevron-right-rounded', 'ant-design/plus-outlined', 'ant-design/right-outlined',
	'ant-design/search-outlined', 'ant-design/close-outlined',
	'ant-design/cloud-upload-outlined', 'ant-design/caret-right-outlined',
	'ant-design/delete-outlined',
	'ant-design/heart-filled'
]);

const nativeOnly = {
	Check: 'WebApp does not import a check icon for a matching Native action.',
	Settings: 'WebApp has no matching settings action icon.',
	Sun: 'WebApp has no theme-toggle action icon.',
	Moon: 'WebApp has no theme-toggle action icon.',
	Refresh: 'WebApp has no matching refresh action icon.',
	Upload: 'WebApp does not import this alternate upload icon for a matching Native action.'
};

const skippedDirectories = new Set(['bin', 'obj', '.artifacts']);

function walk(directory) {
	return fs.readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
		// Build output and local diagnostic copies are not Native source.
		if (skippedDirectories.has(entry.name)) return [];
		const fullPath = path.join(directory, entry.name);
		return entry.isDirectory() ? walk(fullPath) : [fullPath];
	});
}

function getWebImports() {
	const imported = new Set();
	const expression = /from\s+['"]@iconify-icons\/([a-z0-9-]+)\/([a-z0-9-]+)['"]/g;
	for (const file of walk(path.join(webRoot, 'src')).filter((file) => /\.(?:svelte|ts|js)$/.test(file))) {
		const text = fs.readFileSync(file, 'utf8');
		for (const match of text.matchAll(expression)) imported.add(`${match[1]}/${match[2]}`);
	}
	return imported;
}

function iconData(id) {
	const modulePath = `@iconify-icons/${id}`;
	const loaded = webRequire(modulePath);
	return loaded.default ?? loaded;
}

function extractPaths(id, icon) {
	const tags = icon.body.match(/<[^>]+>/g) ?? [];
	const unsupportedTags = tags.filter((tag) => !/^<path\b/i.test(tag));
	if (unsupportedTags.length) {
		throw new Error(`${id}: body contains unsupported SVG element(s): ${unsupportedTags.join(' ')}`);
	}
	const pathTags = tags.filter((tag) => /^<path\b/i.test(tag));
	const paths = pathTags.map((tag) => {
		const data = tag.match(/\bd="([^"]+)"/);
		if (!data) throw new Error(`${id}: path has no simple d attribute: ${tag}`);
		const attributes = [...tag.matchAll(/([\w-]+)="([^"]*)"/g)].map((match) => [match[1], match[2]]);
		const unsupported = attributes.filter(([name, value]) =>
			name === 'transform' || name === 'clip-path' || name === 'mask' ||
			(name === 'fill-rule' && !['evenodd', 'nonzero'].includes(value)) ||
			(name === 'fill' && value !== 'currentColor') || !['d', 'fill', 'fill-rule'].includes(name));
		if (unsupported.length) {
			throw new Error(`${id}: renderer does not preserve path attribute(s): ${unsupported.map(([name]) => name).join(', ')}`);
		}
		const fillRule = attributes.find(([name]) => name === 'fill-rule')?.[1];
		return fillRule === 'evenodd' ? `F0 ${data[1]}` : data[1];
	});
	if (!paths.length) throw new Error(`${id}: no path data found.`);
	return paths;
}

function readUsedKinds() {
	// These names are synthesized by NavigationIcon and state-selection code instead of
	// appearing as literal XAML attributes.
	const kinds = new Set([
		'HomeActive', 'MusicActive', 'LibraryActive', 'HeartActive',
		'Pause', 'LikeFilled', 'VolumeDown', 'VolumeOff'
	]);
	const expression = /(?:Kind|CoverKind|IconKind)\s*=\s*["']([A-Za-z][A-Za-z0-9]*)["']/g;
	for (const file of walk(nativeRoot).filter((file) => /\.(?:axaml|cs)$/.test(file))) {
		const text = fs.readFileSync(file, 'utf8');
		for (const match of text.matchAll(expression)) kinds.add(match[1]);
	}
	return kinds;
}

function main() {
	const webImports = getWebImports();
	const usedKinds = readUsedKinds();
	const icons = {};
	const mismatches = [];
	for (const [kind, id] of Object.entries(mappings)) {
		if (webOnlyImports.has(id) && !webImports.has(id)) {
			mismatches.push(`${kind}: expected Iconify import ${id} was not found under WebApp/src.`);
		}
		if (!webOnlyImports.has(id) && !nativeOnly[kind]) {
			mismatches.push(`${kind}: ${id} is not an exact WebApp import; add an explicit native-only reason if needed.`);
		}
		const icon = iconData(id);
		icons[kind] = { width: icon.width ?? 24, height: icon.height ?? 24, paths: extractPaths(id, icon) };
	}
	for (const kind of usedKinds) {
		if (kind !== 'Brand' && !mappings[kind]) mismatches.push(`${kind}: referenced by Native but absent from the mapping.`);
	}
	for (const [kind, reason] of Object.entries(nativeOnly)) {
		if (usedKinds.has(kind)) console.log(`Native-only: ${kind} — ${reason}`);
	}
	if (mismatches.length) throw new Error(mismatches.join('\n'));

	const json = `${JSON.stringify(icons, null, 2)}\n`;
	if (process.argv.includes('--write')) {
		fs.writeFileSync(iconsPath, json);
		console.log(`Wrote ${Object.keys(icons).length} exact-source icon records to ${iconsPath}`);
		return;
	}
	if (!fs.existsSync(iconsPath) || fs.readFileSync(iconsPath, 'utf8') !== json) {
		throw new Error('Icons.json differs from the mapped WebApp Iconify source. Run with --write to regenerate it.');
	}
	console.log(`Verified ${Object.keys(icons).length} exact-source icon records against the installed WebApp Iconify modules.`);
}

if (require.main === module) main();

module.exports = { mappings };
