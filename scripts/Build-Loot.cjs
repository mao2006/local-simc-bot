// Node 20+, offline. Use the same zhCN DB2 build as the SimC PTR snapshot.
// node scripts/Build-Loot.cjs <journalDir> <clientDir> <simcRootOrGenerated> <output.tsv> [--check]
// journalDir: JournalTier, JournalTierXInstance, JournalInstance, JournalEncounter,
//             JournalEncounterItem (each as NAME.csv or NAME-zhCN-BUILD.csv).
// clientDir: ItemSparse-zhCN-BUILD.csv. Both directories may be the same.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const args = process.argv.slice(2);
const [journalDir, clientDir, simcDir, out, mode] = args;
if (!out || args.length > 5 || (mode && mode !== '--check')) {
  throw Error('Usage: node scripts/Build-Loot.cjs <journalDir> <clientDir> <simcRootOrGenerated> <output.tsv> [--check]');
}
const text = file => fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
const inc = 'item_data_ptr.inc';
const source = text(fs.existsSync(path.join(simcDir, inc))
  ? path.join(simcDir, inc) : path.join(simcDir, 'engine', 'dbc', 'generated', inc));
const build = source.match(/^\/\/ Items,.*?wow build (12\.\d+\.\d+\.\d+)\b/m)?.[1];
if (!build) throw Error('Expected 12.x PTR item data in ' + inc);

// DB2 fields may contain quoted commas, embedded newlines and escaped quotes.
// Keep only the requested columns, as ItemSparse also contains long descriptions.
function read(table, columns, accept) {
  const sparse = table === 'ItemSparse';
  let file = path.join(sparse ? clientDir : journalDir, table + '-zhCN-' + build + '.csv');
  if (!sparse && !fs.existsSync(file)) file = path.join(journalDir, table + '.csv');
  const csv = text(file);
  const field = /(?:"((?:[^"]|"")*)"|([^,"\r\n]*))(,|\r?\n|$)/y;
  let pos = 0, row = [], indexes, width;
  while (pos < csv.length) {
    field.lastIndex = pos;
    const m = field.exec(csv);
    if (!m || field.lastIndex === pos) throw Error('Invalid CSV at ' + pos + ' in ' + file);
    pos = field.lastIndex;
    row.push(m[1] === undefined ? m[2] : m[1].replace(/""/g, '"'));
    if (m[3] === ',') continue;
    if (!indexes) {
      width = row.length;
      indexes = columns.map(key => row.indexOf(key));
      if (indexes.includes(-1)) throw Error('Missing column ' + columns[indexes.indexOf(-1)] + ' in ' + file);
    } else {
      if (row.length !== width) throw Error('Invalid row ending at ' + pos + ' in ' + file);
      accept(...indexes.map(i => row[i].trim()));
    }
    row = [];
  }
  if (!indexes || row.length) throw Error('Incomplete CSV in ' + file);
}

// Use the Midnight journal tier, not the conditional "current season" rotation.
const tiers = new Set(), instances = new Set(), names = new Map(), bosses = new Map();
read('JournalTier', ['ID', 'Expansion'], (id, expansion) => {
  if (expansion === '1200') tiers.add(id);
});
read('JournalTierXInstance', ['JournalTierID', 'JournalInstanceID'], (tier, id) => {
  if (tiers.has(tier)) instances.add(id);
});
read('JournalInstance', ['ID', 'Name_lang'], (id, name) => {
  if (instances.has(id) && name) names.set(id, name);
});
read('JournalEncounter', ['ID', 'JournalInstanceID', 'Name_lang', 'OrderIndex'], (id, instance, name, order) => {
  if (names.has(instance) && name) bosses.set(id, { id, instance, name, order: Number(order) });
});
const drops = [], wanted = new Set();
read('JournalEncounterItem', ['JournalEncounterID', 'ItemID'], (id, item) => {
  if (!bosses.has(id)) return;
  drops.push({ boss: bosses.get(id), item });
  wanted.add(item);
});

// Generated item fields after ID: three flag masks, item level, level and
// skill requirements, quality, then InventoryType. Reject mismatched slots.
const native = new Map();
const itemRow = /^  \{\s*"(?:[^"\\]|\\.)*",\s*(\d+),(?:\s*0x[\da-fA-F]+,){3}(?:\s*\d+,){5}\s*(\d+),/gm;
for (const [, id, type] of source.matchAll(itemRow)) {
  if (wanted.has(id)) native.set(id, type);
}
// Rings, trinkets and generic one-handers start in the first available UI selector.
const slots = {
  1: 'head', 2: 'neck', 3: 'shoulders', 5: 'chest', 6: 'waist', 7: 'legs', 8: 'feet',
  9: 'wrists', 10: 'hands', 11: 'finger1', 12: 'trinket1', 13: 'main_hand', 14: 'off_hand',
  15: 'main_hand', 16: 'back', 17: 'main_hand', 20: 'chest', 21: 'main_hand',
  22: 'off_hand', 23: 'off_hand', 26: 'main_hand'
};
const items = new Map();
read('ItemSparse', ['ID', 'Display_lang', 'ExpansionID', 'ItemLevel', 'InventoryType'],
  (id, name, expansion, level, type) => {
    if (name && expansion === '11' && Number(level) > 1 && slots[type] && native.get(id) === type) {
      items.set(id, slots[type]);
    }
  });
if (!items.size) throw Error('No matching Midnight equipment. Check the DB2 files and SimC item layout.');

// Keep the Worldcore (1327) first, then descending instance ID and journal order.
const priority = boss => boss.instance === '1327' ? Infinity : Number(boss.instance);
drops.sort((a, b) => priority(b.boss) - priority(a.boss) || a.boss.order - b.boss.order || a.item - b.item);
const lines = new Set(), usedInstances = new Set(), usedBosses = new Set();
for (const { boss, item } of drops) {
  if (!items.has(item)) continue;
  const namesZh = [names.get(boss.instance), boss.name];
  if (namesZh.some(s => /[\t\r\n]/.test(s) || !/[\u3400-\u9fff]/.test(s))) {
    throw Error('Invalid zhCN instance or boss name for encounter ' + boss.id);
  }
  lines.add([...namesZh, item, items.get(item)].join('\t'));
  usedInstances.add(boss.instance);
  usedBosses.add(boss.id);
}
// Explicit CRLF and no BOM for identical output on Windows and other platforms.
const result = Buffer.from([...lines].join('\r\n') + '\r\n', 'utf8');
if (mode === '--check') {
  if (!result.equals(fs.readFileSync(out))) throw Error('Generated loot differs from ' + out);
} else {
  fs.writeFileSync(out, result);
}
console.log({ build, instances: usedInstances.size, bosses: usedBosses.size, items: items.size,
  rows: lines.size, bytes: result.length, status: mode === '--check' ? 'identical' : 'written' });
