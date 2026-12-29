// PostToolUse hook. After an edit in CRMApi/database/tables or routines, rebuilds the three generated SQL files.
// It only writes files on this PC. It never connects to a database.
'use strict';

const fs = require('fs');
const path = require('path');
const { spawnSync } = require('child_process');

function report(message) {
  // On PostToolUse, exit 2 does not undo the edit. It shows the message to Claude.
  process.stderr.write(`rebuild-sql.js: ${message}\n`);
  process.exit(2);
}

let text = '';
process.stdin.setEncoding('utf8');
process.stdin.on('data', (chunk) => { text += chunk; });
process.stdin.on('end', () => {
  let input;
  try {
    input = JSON.parse(text.replace(/^\uFEFF/, ''));
  } catch {
    report('the hook input is not valid JSON, so the SQL was not rebuilt.');
  }

  const edited = path.resolve(String((input.tool_input || {}).file_path || '')).toLowerCase();
  const database = path.resolve(__dirname, '..', '..', 'CRMApi', 'database');
  const isSource = ['tables', 'routines'].some((folder) => path.dirname(edited) === path.join(database, folder).toLowerCase());
  if (!isSource || !edited.endsWith('.sql')) return;

  // The user may have typed real passwords over CHANGE_ME in install_all.sql. Rebuilding would erase them.
  const placeholders = (file) => (fs.readFileSync(path.join(database, file), 'utf8').match(/CHANGE_ME/g) || []).length;
  if (fs.existsSync(path.join(database, 'install_all.sql'))
      && placeholders('install_all.sql') !== placeholders('01_roles_and_schema.sql')) {
    report('install_all.sql seems to hold passwords typed in by hand, so nothing was rebuilt. Ask the user before running database/build.ps1.');
  }

  const result = spawnSync('powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(database, 'build.ps1')],
    { encoding: 'utf8', timeout: 45000, windowsHide: true });
  if (result.error || result.status !== 0) {
    report(`database/build.ps1 failed, so the generated SQL is out of date. ${result.error ? result.error.message : result.stderr}`);
  }
});
