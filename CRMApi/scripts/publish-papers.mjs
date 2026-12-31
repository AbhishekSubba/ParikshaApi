// Publishes the draft tests that import-papers.mjs made, all at once.
//
//   node scripts/publish-papers.mjs --email you@gmail.com [--only "JEE Main 2022"] [--api http://localhost:5001]             lists them, changes nothing
//   node scripts/publish-papers.mjs --email you@gmail.com [--only "JEE Main 2022"] [--api http://localhost:5001] --publish   publishes them
//
// Each test takes the same steps as in the app: sent, approved, published. So the API has to run on this PC in Development with
// Auth:EnableDevLogin on, and the email has to belong to an Admin or the SuperAdmin.
// A published test opens at once and stays open. It cannot become a draft again, only be closed.
// Running it again takes only what is not live yet. It touches no other test, and no series: a test is in the students' lists once its series is published too.
import { readFile } from 'node:fs/promises';

const args = Object.fromEntries(process.argv.slice(2).join(' ').split('--').filter(Boolean).map((part) => {
  const [name, ...value] = part.trim().split(' ');
  return [name, value.join(' ') || true];
}));
const unknown = Object.keys(args).filter((name) => !['email', 'only', 'api', 'publish'].includes(name));
if (unknown.length > 0) throw new Error(`Unknown option: --${unknown[0]}`);
if (args.only === true) throw new Error('Say which tests: --only "JEE Main 2022"');
if (args.publish !== undefined && args.publish !== true) throw new Error('--publish takes no value. Use --only to choose tests.');
const api = String(args.api ?? 'http://localhost:5001').replace(/\/+$/, '');
if (!['localhost', '127.0.0.1', '[::1]'].includes(new URL(api).hostname)) throw new Error('This script only works with an API on this PC.');
if (!args.email || args.email === true) throw new Error('Give the email of an Admin: --email you@gmail.com');

const SERIES = { 'jee-main': 'JEE Main previous-year papers', 'jee-advanced': 'JEE Advanced previous-year papers' };
const { papers } = JSON.parse(await readFile(new URL('../papers-data/papers.json', import.meta.url), 'utf8'));

let token = '';
let signedInAt = 0;
async function call(method, path, body) {
  // An access token lasts 15 minutes.
  if (Date.now() - signedInAt > 8 * 60_000) {
    const response = await fetch(`${api}/api/v1/auth/dev-login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: args.email }) });
    if (!response.ok) throw new Error(`Could not sign in (${response.status}). Is the API running in Development with Auth:EnableDevLogin on?`);
    const session = await response.json();
    token = session.accessToken ?? session.tokens?.accessToken;
    signedInAt = Date.now();
  }
  const response = await fetch(`${api}/api/v1${path}`, {
    method,
    headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (response.status === 429) {
    await new Promise((resolve) => { setTimeout(resolve, 3000); });
    return call(method, path, body);
  }
  const text = await response.text();
  if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${text.slice(0, 400)}`);
  return text ? JSON.parse(text) : null;
}

const listed = await call('GET', '/admin/series');
const series = new Map((listed.items ?? listed).map((item) => [item.name, item]));
const tests = [];
for (let page = 1; ; page += 1) {
  const rows = await call('GET', `/admin/tests?page=${page}&pageSize=50`);
  tests.push(...rows.items);
  if (page * 50 >= rows.total || rows.items.length === 0) break;
}

// Only what the import made: the name of a complete paper, in the series the import put it in.
const wanted = papers.filter((paper) => paper.test && (!args.only || paper.title.toLowerCase().includes(args.only.toLowerCase())));
const work = [];
const notes = [];
let live = 0;
for (const paper of wanted) {
  const home = paper.series ?? SERIES[paper.exam];
  const named = tests.filter((test) => test.name === paper.title);
  if (named.length !== 1) {
    notes.push(`${paper.title}: ${named.length === 0 ? 'there is no such test' : `${named.length} tests have this name`}. Left alone.`);
    continue;
  }
  const test = await call('GET', `/admin/tests/${named[0].id}`);
  const questions = test.sections.reduce((sum, section) => sum + section.questionIds.length, 0);
  if (['live', 'scheduled', 'ended'].includes(test.status)) live += 1;
  else if (test.seriesId !== series.get(home)?.id) notes.push(`${paper.title}: not in the series "${home}". Left alone.`);
  else if (questions !== paper.asSet) notes.push(`${paper.title}: has ${questions} questions, the paper ${paper.asSet}. Left alone.`);
  else if (test.rules.shuffleOptions) notes.push(`${paper.title}: "shuffle options" is on, but A to D are part of the pictures. Left alone.`);
  else if (test.reviewStatus === 'changes-requested') notes.push(`${paper.title}: an Admin asked for changes. Left alone.`);
  else work.push({ paper, test, home });
}

console.log(`${wanted.length} past papers${args.only ? ` with "${args.only}" in the name` : ''}. Already published: ${live}. To publish: ${work.length}. Left alone: ${notes.length}.`);
for (const home of new Set(work.map((item) => item.home))) {
  const names = work.filter((item) => item.home === home).map((item) => item.paper.title);
  console.log(`\n${home} (this series is ${series.get(home).status}): ${names.length}`);
  for (const name of names) console.log(`  ${name}`);
}
if (notes.length > 0) console.log(`\nLeft alone:\n${notes.map((line) => `  ${line}`).join('\n')}`);
if (args.publish !== true) {
  console.log('\nNothing was changed. Add --publish to publish these tests.');
  process.exit(0);
}

let done = 0;
const failed = [];
for (const { paper, test } of work) {
  try {
    let now = test;
    // A run that stopped halfway goes on from the step it reached.
    if (now.reviewStatus === 'draft') now = await call('POST', `/admin/tests/${test.id}/submit`);
    if (now.reviewStatus === 'submitted') now = await call('POST', `/admin/tests/${test.id}/approve`, { submittedAt: now.submittedAt });
    now = await call('POST', `/admin/tests/${test.id}/publish`, {});
    if (now.status !== 'live') throw new Error(`it is ${now.status}, not live`);
    done += 1;
  } catch (error) {
    failed.push(`${paper.title}: ${error.message}`);
  }
}
console.log(`\nPublished ${done} tests. Failed: ${failed.length}.`);
for (const line of failed) console.log(`  ${line}`);
const hidden = [...new Set(work.map((item) => item.home))].filter((home) => series.get(home).status !== 'published');
if (hidden.length > 0) console.log(`These series are not published, so their tests are not in the students' lists yet. Publish the series in the app when you are ready: ${hidden.join(', ')}.`);
if (failed.length > 0) process.exitCode = 1;
