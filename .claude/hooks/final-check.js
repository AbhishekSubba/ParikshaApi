// Stop hook. Before Claude finishes, checks three things that nothing else enforces. It only reads files.
// Exit 0 = Claude may stop, exit 2 = Claude reads the problems and continues. It asks only once per reply, so it cannot loop.
'use strict';

const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..', '..');
const read = (...parts) => fs.readFileSync(path.join(root, ...parts), 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n');
const list = (...parts) => fs.readdirSync(path.join(root, ...parts));

/** The generated SQL holds every source file, and nothing from a file that is gone. */
function checkSql() {
  const problems = [];
  for (const [folder, target] of [['tables', '02_tables.sql'], ['routines', '03_routines.sql']]) {
    const generated = read('CRMApi', 'database', target);
    const sources = list('CRMApi', 'database', folder).filter((name) => name.endsWith('.sql'));
    // The build rewrites the "select app_drop_routine" line, so the text before and after it is compared.
    const stale = sources.filter((name) => !generated.includes(`-- ${folder}/${name}\n`)
      || !read('CRMApi', 'database', folder, name).split(/^select app_drop_routine\('[a-z0-9_]+'\);[ \t]*$/m).every((part) => generated.includes(part)));
    const gone = [...generated.matchAll(new RegExp(`^-- ${folder}/(\\S+\\.sql)$`, 'gm'))].map((match) => match[1]).filter((name) => !sources.includes(name));
    if (stale.length + gone.length > 0) {
      problems.push(`${target} is out of date for ${[...stale, ...gone].slice(0, 5).join(', ')}. Run database/build.ps1 from CRMApi.`);
    }
  }
  return problems;
}

/** English and Hindi have the same keys. */
function checkText() {
  const keys = (language) => {
    const found = new Set();
    const walk = (node, prefix) => {
      for (const [key, value] of Object.entries(node)) {
        if (value !== null && typeof value === 'object') walk(value, `${prefix}${key}.`);
        else found.add(prefix + key);
      }
    };
    walk(JSON.parse(read('CRMUI', 'src', 'i18n', 'locales', `${language}.json`)), '');
    return found;
  };
  const english = keys('en');
  const hindi = keys('hi');
  const problems = [];
  const missing = [...english].filter((key) => !hindi.has(key));
  const extra = [...hindi].filter((key) => !english.has(key));
  if (missing.length > 0) problems.push(`hi.json lacks ${missing.length} key(s) that en.json has: ${missing.slice(0, 5).join(', ')}.`);
  if (extra.length > 0) problems.push(`en.json lacks ${extra.length} key(s) that hi.json has: ${extra.slice(0, 5).join(', ')}.`);
  return problems;
}

/** Every API action says who may call it. There is no fallback policy, so an action that says nothing is public. */
function checkAuthorize() {
  const problems = [];
  const says = (text) => /\[[^\]]*\b(?:Authorize|AllowAnonymous)\b/.test(text);
  for (const name of list('CRMApi', 'src', 'Pariksha.Api', 'Controllers').filter((file) => file.endsWith('Controller.cs'))) {
    const code = read('CRMApi', 'src', 'Pariksha.Api', 'Controllers', name).replace(/^\s*\/\/.*$/gm, '');
    const start = code.search(/^\s*public\s+(?:sealed\s+|abstract\s+|partial\s+)*class\s/m);
    if (start < 0 || says(code.slice(0, start))) continue;
    // One block of attributes, then the method it belongs to.
    for (const match of code.slice(start).matchAll(/((?:^[ \t]*\[.*\][ \t]*\n)+)[ \t]*public\s[^\n(]*?(\w+)\s*\(/gm)) {
      if (/\[[^\]]*\bHttp(?:Get|Post|Put|Patch|Delete)\b/.test(match[1]) && !says(match[1])) {
        problems.push(`${name}: ${match[2]} has neither [Authorize] nor [AllowAnonymous], so anyone can call it.`);
      }
    }
  }
  return problems;
}

let text = '';
process.stdin.setEncoding('utf8');
process.stdin.on('data', (chunk) => { text += chunk; });
process.stdin.on('end', () => {
  // True when Claude is already continuing because of a Stop hook. Stopping here is what prevents a loop.
  if (JSON.parse(text.replace(/^\uFEFF/, '')).stop_hook_active) return;

  const problems = [];
  for (const check of [checkSql, checkText, checkAuthorize]) {
    try {
      problems.push(...check());
    } catch (error) {
      problems.push(`${check.name} could not run: ${error.message}`);
    }
  }
  if (problems.length === 0) return;
  process.stderr.write(`final-check.js found:\n- ${problems.join('\n- ')}\n`
    + 'Fix what this task caused. If a problem was there before, or the user asked for no changes, do not fix it: tell the user.\n');
  process.exitCode = 2;
});
