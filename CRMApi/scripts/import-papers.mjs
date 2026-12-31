// Adds the questions of earlier papers to the question bank, and makes a draft test of every complete paper.
//
//   node scripts/import-papers.mjs --email you@gmail.com [--api http://localhost:5001] [--data papers-data/papers.json] [--dry-run]
//
// It works through the API, signed in with the development login, so every question passes the same checks as one typed by hand.
// The API has to run on this PC in Development with Auth:EnableDevLogin on. The email has to belong to an Admin or the SuperAdmin.
// Running it again adds only what is missing. It never changes or deletes anything, and it publishes no test and no series.
import { readFile } from 'node:fs/promises';

const args = Object.fromEntries(process.argv.slice(2).join(' ').split('--').filter(Boolean).map((part) => {
  const [name, ...value] = part.trim().split(' ');
  return [name, value.join(' ') || true];
}));
const api = String(args.api ?? 'http://localhost:5001').replace(/\/+$/, '');
const host = new URL(api).hostname;
if (!['localhost', '127.0.0.1', '[::1]'].includes(host)) throw new Error('This script only works with an API on this PC.');
if (!args.email || args.email === true) throw new Error('Give the email of an Admin: --email you@gmail.com');

const TOPIC = 'Previous-year papers';
const SERIES = { 'jee-main': 'JEE Main previous-year papers', 'jee-advanced': 'JEE Advanced previous-year papers' };
const { papers } = JSON.parse(await readFile(args.data ?? new URL('../papers-data/papers.json', import.meta.url), 'utf8'));

let token = '';
let signedInAt = 0;
let signingIn = null;
async function signIn() {
  const response = await fetch(`${api}/api/v1/auth/dev-login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: args.email }) });
  if (!response.ok) throw new Error(`Could not sign in (${response.status}). Is the API running in Development with Auth:EnableDevLogin on?`);
  const body = await response.json();
  token = body.accessToken ?? body.tokens?.accessToken;
  signedInAt = Date.now();
}
async function call(method, path, body) {
  // An access token lasts 15 minutes.
  if (Date.now() - signedInAt > 8 * 60_000) await (signingIn ??= signIn().finally(() => { signingIn = null; }));
  const response = await fetch(`${api}/api/v1${path}`, {
    method,
    headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${text.slice(0, 600)}`);
  return text ? JSON.parse(text) : null;
}

const labelOf = (paper, question) => `${paper.title}, Question ${question.n}`;
// The official papers have an answer key but no worked solutions, and the bank wants something to show after the test.
const rounded = (value) => String(Number(value.toFixed(6)));
const numberText = ({ value, tolerance }) => (tolerance > 0 ? `${rounded(value - tolerance)} to ${rounded(value + tolerance)}` : rounded(value));
// An AIEEE paper numbers its options (1) to (4), the app calls them A to D.
const optionText = (paper, key) => `Option ${paper.optionLabels?.['ABCD'.indexOf(key)] ?? key}`;
const answerText = (paper, { keys, numeric }) => (numeric ? numberText(numeric) : paper.optionLabels ? keys.map((key) => optionText(paper, key)).join(', ') : keys.join(', '));
// What the answer rests on, said to the student as it is.
const SOURCES = {
  official: (answer) => `Official answer: ${answer}. The official paper has no worked solution.`,
  'provisional-final': (answer) => `Answer in NTA's key, titled "Provisional Final Key": ${answer}. The official paper has no worked solution.`,
  provisional: (answer) => `Answer in the provisional official key: ${answer}. The final key may differ. The official paper has no worked solution.`,
  coaching: (answer) => `Answer: ${answer}. It comes from a coaching institute's key, not from an official one.`,
  corrected: (answer, key) => `Answer: ${answer}. A coaching institute's key gives ${key}, but working the question out shows that this is wrong. There is no official key to compare with.`,
  both: (answer, key) => `Answer: ${answer}. Both are right as the question is printed. A coaching institute's key gives only ${key}. There is no official key to compare with.`,
};
function solutionOf(paper, question) {
  if (question.marksToAll) return '<p>The official key gives everyone full marks for this question.</p>';
  const answer = [question, ...question.alternates].map((item) => answerText(paper, item)).join(' or ');
  return `<p>${SOURCES[question.source ?? paper.source ?? 'official'](answer, question.keyAnswer && optionText(paper, question.keyAnswer))}</p>`;
}
const marking = ([correct, wrong]) => ({ correct, wrong });
function inputOf(paper, question) {
  const label = labelOf(paper, question);
  const options = question.type === 'numerical' ? [] : ['A', 'B', 'C', 'D'].map((key) => ({ key, text: { html: `<p>${optionText(paper, key)}</p>` } }));
  // A question the exam dropped has no right answer. The form still wants one, and everyone gets the marks whatever it is.
  const keys = question.marksToAll && options.length > 0 ? ['A'] : question.keys;
  return {
    exam: 'jee', subject: question.subject, topic: TOPIC, type: question.type, difficulty: 'medium',
    stem: { html: `<p>${label}</p>` }, options, correctKeys: keys, numericAnswer: question.numeric ?? undefined,
    solution: { html: solutionOf(paper, question) }, marking: marking(question.marks),
    figure: { src: question.picture, alt: `The question and its options as printed: ${label}` },
    alternateAnswers: question.alternates, marksToAll: question.marksToAll,
  };
}

await signIn();
const total = papers.reduce((sum, paper) => sum + paper.questions.length, 0);

// ---------------------------------------------------------------- what is there already
const subjects = (await call('GET', '/admin/taxonomy/manage')).find((exam) => exam.exam === 'jee')?.subjects ?? [];
for (const name of ['Physics', 'Chemistry', 'Mathematics']) {
  const subject = subjects.find((item) => item.name === name);
  if (!subject) throw new Error(`The JEE subject ${name} is missing. Add it under subjects and topics first.`);
  if (!subject.topics.some((topic) => topic.name === TOPIC) && !args['dry-run']) await call('POST', `/admin/taxonomy/subjects/${subject.id}/topics`, { name: TOPIC });
}
const have = new Map();
for (let page = 1; ; page += 1) {
  const rows = await call('GET', `/admin/questions?exam=jee&topic=${encodeURIComponent(TOPIC)}&page=${page}&pageSize=100`);
  for (const row of rows.items) if (row.status !== 'archived') have.set(row.stemPreview.trim(), row.id);
  if (page * 100 >= rows.total || rows.items.length === 0) break;
}
console.log(`${papers.length} papers, ${total} questions. Already in the bank: ${have.size}.`);

// ---------------------------------------------------------------- questions
const waiting = papers.flatMap((paper) => paper.questions.map((question) => ({ paper, question }))).filter(({ paper, question }) => !have.has(labelOf(paper, question)));
if (args['dry-run']) {
  console.log(`Would add ${waiting.length} questions.`);
  process.exit(0);
}
const failed = [];
let added = 0;
const queue = [...waiting];
await Promise.all(Array.from({ length: 4 }, async () => {
  for (let item = queue.shift(); item; item = queue.shift()) {
    const label = labelOf(item.paper, item.question);
    try {
      const saved = await call('POST', '/admin/questions', { status: 'published', question: inputOf(item.paper, item.question) });
      have.set(label, saved.id);
      added += 1;
      if (added % 500 === 0) console.log(`  ${added} of ${waiting.length}`);
    } catch (error) {
      failed.push(`${label}: ${error.message}`);
      if (failed.length > 20) queue.length = 0;
    }
  }
}));
console.log(`Added ${added} questions. Failed: ${failed.length}.`);
for (const line of failed.slice(0, 20)) console.log(`  ${line}`);
if (failed.length > 0) process.exit(1);

// ---------------------------------------------------------------- a draft test of every complete paper
const seriesIds = {};
const allSeries = await call('GET', '/admin/series');
const seriesOf = (paper) => paper.series ?? SERIES[paper.exam];
for (const { exam, name } of new Map(papers.filter((paper) => paper.test).map((paper) => [seriesOf(paper), { exam: paper.exam, name: seriesOf(paper) }])).values()) {
  const found = (allSeries.items ?? allSeries).find((item) => item.name === name);
  seriesIds[name] = (found ?? await call('POST', '/admin/series', { name, exam, kind: 'previous-year', price: 0, mrp: 0, validityMonths: 12 })).id;
}
const names = new Set();
for (let page = 1; ; page += 1) {
  const rows = await call('GET', `/admin/tests?page=${page}&pageSize=50`);
  for (const row of rows.items) names.add(row.name);
  if (page * 50 >= rows.total || rows.items.length === 0) break;
}
let tests = 0;
for (const paper of papers.filter((item) => item.test && !names.has(item.title))) {
  const sections = paper.subjects.flatMap((subject) => paper.sections.map((section, index) => {
    const [correct, wrong, partial] = section.marks;
    const ids = paper.questions.filter((q) => q.subject === subject && q.section === index + 1).sort((a, b) => a.n - b.n).map((q) => have.get(labelOf(paper, q)));
    return {
      id: '', name: paper.sections.length === 1 ? subject : `${subject} · Section ${index + 1}`, subject, questionCount: section.count, questionIds: ids,
      marking: [{ type: section.type, correct, wrong, ...(partial ? { partialPerOption: partial } : {}) }], ...(section.max ? { maxAttemptQuestions: section.max } : {}),
    };
  }));
  await call('POST', '/admin/tests', { test: {
    name: paper.title, seriesId: seriesIds[seriesOf(paper)], exam: paper.exam, durationMinutes: 180, languages: ['en'], timingMode: 'overall', sections, kind: 'full',
    // The letters A to D are part of the picture, so the options must stay in their order.
    rules: { shuffleQuestions: false, shuffleOptions: false, warnOnTabSwitch: true, tabSwitchLimit: 0, showAnswersAfterTest: true, allowPause: true },
    accessMode: 'free', maxAttempts: 5, examYear: paper.year, ...(paper.paperNo ? { paperNo: paper.paperNo } : {}),
  } });
  tests += 1;
}
console.log(`Made ${tests} draft tests. Publish them in the app when you have looked at them.`);
