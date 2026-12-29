import { ApiError } from '@/api/errors';
import { isGmail } from '@/lib/gmail';
import { parseCsv, toCsv } from '@/lib/csv';
import type {
  Difficulty,
  ExamFamily,
  ImportKind,
  ImportPreview,
  ImportResult,
  ImportRowError,
  QuestionInput,
  QuestionType,
  RichText,
} from '@/types';
import { html as richHtml, tex } from '../papers/helpers';
import { plainText } from '../text';
import { addDrafts, allQuestions, markingOf } from './bank';
import { generate, subjectsByExam } from './content';
import { addImportedStudents, allStudents, listBatches } from './people';
import { overlay, persist } from './store';
import { topicsFor } from './taxonomy';

// ------------------------------------------------------------------ Reading the file

export interface SheetData {
  sheetName: string;
  /** The first row is the header. Every cell is text. */
  rows: string[][];
}

function cellText(value: unknown): string {
  if (value === null || value === undefined) return '';
  if (value instanceof Date) return value.toISOString().slice(0, 10);
  return String(value).trim();
}

/** Reads the first sheet of an .xlsx file, or a .csv file. The Excel reader loads only when it is needed. */
export async function readSheet(file: File): Promise<SheetData> {
  const name = file.name.toLowerCase();
  if (name.endsWith('.csv') || file.type === 'text/csv') {
    return { sheetName: 'CSV file', rows: parseCsv(await file.text()).map((row) => row.map((cell) => cell.trim())) };
  }
  if (name.endsWith('.xlsx')) {
    const { default: readXlsxFile, readSheetNames } = await import('read-excel-file');
    const names = await readSheetNames(file);
    const rows = await readXlsxFile(file);
    return { sheetName: names[0] ?? 'Sheet1', rows: rows.map((row) => row.map(cellText)) };
  }
  throw new ApiError(415, { code: 'FILE_TYPE_NOT_SUPPORTED', message: 'Upload an Excel file (.xlsx) or a CSV file (.csv).' });
}

// ------------------------------------------------------------------ Helpers for checking cells

const normal = (text: string): string => text.toLowerCase().replace(/[^a-z0-9]/g, '');

interface ColumnSpec {
  label: string;
  /** Header names that mean this column, ignoring case and punctuation. */
  names: string[];
  required: boolean;
}

function headerIndex(header: string[], columns: Record<string, ColumnSpec>): { index: Record<string, number>; missing: string[] } {
  const index: Record<string, number> = {};
  const missing: string[] = [];
  const normalised = header.map(normal);
  for (const [key, spec] of Object.entries(columns)) {
    const found = normalised.findIndex((cell) => spec.names.includes(cell));
    if (found >= 0) index[key] = found;
    else if (spec.required) missing.push(spec.label);
  }
  return { index, missing };
}

function commonPrefix(a: string, b: string): number {
  let n = 0;
  while (n < a.length && n < b.length && a[n] === b[n]) n += 1;
  return n;
}

function distance(a: string, b: string): number {
  const row = Array.from({ length: b.length + 1 }, (_, i) => i);
  for (let i = 1; i <= a.length; i += 1) {
    let previous = row[0] ?? 0;
    row[0] = i;
    for (let j = 1; j <= b.length; j += 1) {
      const above = row[j] ?? 0;
      row[j] = Math.min(above + 1, (row[j - 1] ?? 0) + 1, previous + (a[i - 1] === b[j - 1] ? 0 : 1));
      previous = above;
    }
  }
  return row[b.length] ?? 0;
}

/** The option that is most like what was typed, or undefined when nothing is close. */
export function didYouMean(typed: string, options: readonly string[]): string | undefined {
  const wanted = typed.trim().toLowerCase();
  if (wanted.length === 0) return undefined;
  let best: { option: string; score: number } | undefined;
  for (const option of options) {
    const lower = option.toLowerCase();
    const shared = commonPrefix(wanted, lower);
    const close = distance(wanted, lower) <= 2 || (shared >= 4 && shared >= Math.min(wanted.length, lower.length) * 0.6);
    if (close && (!best || shared > best.score)) best = { option, score: shared };
  }
  return best?.option;
}

// ------------------------------------------------------------------ Questions

const questionColumns: Record<string, ColumnSpec> = {
  exam: { label: 'Exam', names: ['exam'], required: true },
  subject: { label: 'Subject', names: ['subject'], required: true },
  topic: { label: 'Topic', names: ['topic'], required: true },
  type: { label: 'Type', names: ['type', 'questiontype'], required: true },
  difficulty: { label: 'Difficulty', names: ['difficulty', 'level'], required: true },
  stem: { label: 'Question text', names: ['questiontext', 'question', 'stem'], required: true },
  a: { label: 'Option A', names: ['optiona', 'a'], required: true },
  b: { label: 'Option B', names: ['optionb', 'b'], required: true },
  c: { label: 'Option C', names: ['optionc', 'c'], required: true },
  d: { label: 'Option D', names: ['optiond', 'd'], required: true },
  answer: { label: 'Correct answer', names: ['correctanswer', 'answer', 'correct'], required: true },
  numeric: { label: 'Numeric answer', names: ['numericanswer', 'numeric'], required: false },
  tolerance: { label: 'Tolerance', names: ['tolerance'], required: false },
  solution: { label: 'Solution', names: ['solution', 'explanation'], required: false },
  marks: { label: 'Marks', names: ['marks', 'correctmarks'], required: false },
  negative: { label: 'Negative marks', names: ['negativemarks', 'negative'], required: false },
  image: { label: 'Image URL', names: ['imageurl', 'image', 'figure'], required: false },
};

const examNames: Record<string, ExamFamily> = {
  jee: 'jee',
  jeemain: 'jee',
  jeeadvanced: 'jee',
  neet: 'neet',
  neetug: 'neet',
  upsc: 'upsc',
  upscprelims: 'upsc',
  ssc: 'ssc',
  ssccgl: 'ssc',
  banking: 'banking',
  bank: 'banking',
  bankpo: 'banking',
};

const examLabel: Record<ExamFamily, string> = { jee: 'JEE', neet: 'NEET', upsc: 'UPSC', ssc: 'SSC', banking: 'Banking' };

const typeNames: Record<string, QuestionType> = {
  single: 'single',
  singlecorrect: 'single',
  mcq: 'single',
  multiple: 'multiple',
  multiplecorrect: 'multiple',
  numerical: 'numerical',
  numeric: 'numerical',
  integer: 'numerical',
};

const difficultyNames: Record<string, Difficulty> = { easy: 'easy', medium: 'medium', hard: 'hard' };
const difficultyAliases: Record<string, string> = {
  tough: 'Hard',
  difficult: 'Hard',
  hard: 'Hard',
  moderate: 'Medium',
  average: 'Medium',
  simple: 'Easy',
};

const IMAGE_URL = /^https:\/\/[^\s/]+\/[^\s]*\.(png|jpe?g|gif|webp|svg)(\?[^\s]*)?$/i;

/** A formula that does not close its braces, found by reading it left to right. */
function bracesProblem(latex: string): string | undefined {
  const open: number[] = [];
  for (let i = 0; i < latex.length; i += 1) {
    const char = latex[i];
    if (char === '\\') {
      i += 1;
    } else if (char === '{') {
      open.push(i);
    } else if (char === '}') {
      if (open.pop() === undefined) return 'a closing brace has no opening brace';
    }
  }
  const last = open[open.length - 1];
  if (last === undefined) return undefined;
  const commands = [...latex.slice(0, last).matchAll(/\\[a-zA-Z]+/g)];
  const command = commands[commands.length - 1]?.[0];
  return command ? `a brace is not closed after ${command}` : 'a brace is not closed';
}

interface Converted {
  value: RichText;
  problem?: string;
}

/** Text from a cell into rich text. Formulas are written between dollar signs: $\frac{1}{2}mv^2$. */
export function richFromCell(text: string): Converted {
  const parts = text.split('$');
  if (parts.length % 2 === 0) {
    return { value: richHtml(''), problem: 'A formula starts with $ but does not end with one' };
  }
  let output = '';
  for (const [index, part] of parts.entries()) {
    if (index % 2 === 1) {
      const problem = bracesProblem(part);
      if (problem) return { value: richHtml(''), problem: `Formula is not valid LaTeX: ${problem}` };
      output += tex(part);
    } else {
      output += part.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/\r?\n/g, '<br>');
    }
  }
  return { value: richHtml(output.length > 0 ? `<p>${output}</p>` : '') };
}

const numberFrom = (text: string): number => Number(text.replace(/[−–]/g, '-').replace(/,/g, '').trim());

interface QuestionRowResult {
  errors: ImportRowError[];
  question?: QuestionInput;
}

function checkQuestionRow(cells: string[], index: Record<string, number>, rowNumber: number): QuestionRowResult {
  const get = (key: string): string => {
    const at = index[key];
    return at === undefined ? '' : (cells[at] ?? '').trim();
  };
  const errors: ImportRowError[] = [];
  const fail = (column: string, message: string, fix: string): void => {
    errors.push({ row: rowNumber, column, message, fix });
  };

  // Exam, subject, topic
  const examText = get('exam');
  const exam = examNames[normal(examText)];
  if (!exam) {
    fail('Exam', examText ? `"${examText}" is not an exam we teach.` : 'The exam is empty.', 'Use JEE, NEET, UPSC, SSC or Banking.');
  }

  const subjects = exam ? subjectsByExam[exam] : [];
  const subjectText = get('subject');
  const subject = subjects.find((item) => item.toLowerCase() === subjectText.toLowerCase());
  if (exam && !subject) {
    const guess = didYouMean(subjectText, subjects);
    fail(
      'Subject',
      subjectText ? `Subject "${subjectText}" was not found for ${examLabel[exam]}.` : 'The subject is empty.',
      guess ? `Did you mean "${guess}"?` : `Use one of: ${subjects.join(', ')}.`,
    );
  }

  const topicText = get('topic');
  let topic: string | undefined;
  if (exam && subject) {
    const topics = topicsFor(exam, subject);
    topic = topics.find((item) => item.toLowerCase() === topicText.toLowerCase());
    if (!topic) {
      const guess = didYouMean(topicText, topics);
      fail(
        'Topic',
        topicText ? `Topic "${topicText}" was not found in ${subject}.` : 'The topic is empty.',
        guess ? `Did you mean "${guess}"?` : 'Pick a topic from the filter list in the question bank.',
      );
    }
  }

  // Type and difficulty
  const typeText = get('type');
  const type = typeNames[normal(typeText)];
  if (!type) {
    fail('Type', typeText ? `"${typeText}" is not a question type we can import.` : 'The type is empty.', 'Use Single, Multiple or Numerical.');
  }

  const difficultyText = get('difficulty');
  const difficulty = difficultyNames[normal(difficultyText)];
  if (!difficulty) {
    const alias = difficultyAliases[normal(difficultyText)];
    fail(
      'Difficulty',
      difficultyText ? `"${difficultyText}" is not one of Easy, Medium or Hard.` : 'The difficulty is empty.',
      alias ? `Use "${alias}".` : 'Use Easy, Medium or Hard.',
    );
  }

  // Question text, options, solution: each may hold formulas
  const stem = richFromCell(get('stem'));
  if (get('stem').length === 0) fail('Question text', 'The question text is empty.', 'Write the question in this column.');
  else if (stem.problem) fail('Question text', `${stem.problem}.`, stem.problem.includes('brace') ? 'Add the missing closing brace.' : 'Add the closing $ sign.');

  const solution = richFromCell(get('solution'));
  if (solution.problem) fail('Solution', `${solution.problem}.`, solution.problem.includes('brace') ? 'Add the missing closing brace.' : 'Add the closing $ sign.');

  const options = (['a', 'b', 'c', 'd'] as const).map((key, position) => {
    const label = `Option ${'ABCD'[position] ?? 'A'}`;
    const text = get(key);
    const converted = richFromCell(text);
    if (type && type !== 'numerical') {
      if (text.length === 0) {
        fail(label, `${label} is empty. ${type === 'multiple' ? 'Multiple' : 'Single'}-correct questions need four options.`, `Fill in option ${'ABCD'[position] ?? 'A'}.`);
      } else if (converted.problem) {
        fail(label, `${converted.problem}.`, converted.problem.includes('brace') ? 'Add the missing closing brace.' : 'Add the closing $ sign.');
      }
    }
    return { key: 'ABCD'[position] ?? 'A', text: converted.value };
  });

  // Answer
  let correctKeys: string[] = [];
  let numericAnswer: QuestionInput['numericAnswer'];
  if (type === 'numerical') {
    const numericText = get('numeric');
    const value = numberFrom(numericText);
    if (numericText.length === 0) {
      fail('Numeric answer', 'Numerical questions need a numeric answer.', 'Enter the answer as a number, for example 12.5.');
    } else if (!Number.isFinite(value)) {
      fail('Numeric answer', `The value "${numericText}" is not a number.`, 'Enter digits only, for example 12.5.');
    } else {
      const toleranceText = get('tolerance');
      const tolerance = toleranceText.length === 0 ? 0 : numberFrom(toleranceText);
      if (!Number.isFinite(tolerance) || tolerance < 0) {
        fail('Tolerance', `The value "${toleranceText}" is not a valid tolerance.`, 'Enter 0 for an exact answer, or a number such as 0.5.');
      } else {
        numericAnswer = { value, tolerance };
      }
    }
  } else if (type) {
    const answerText = get('answer');
    const letters = [...new Set(answerText.toUpperCase().split(/[\s,;/&]+/).filter((letter) => letter.length > 0))];
    const bad = letters.find((letter) => !['A', 'B', 'C', 'D'].includes(letter));
    if (bad) {
      fail('Correct answer', `"${bad}" is not a valid answer. Use A, B, C or D.`, 'Change it to a letter from A to D.');
    } else if (letters.length === 0) {
      if (type === 'multiple') fail('Correct answer', 'A multiple-correct question needs at least one correct option.', 'Enter answers like A,C.');
      else fail('Correct answer', 'The correct answer is empty.', 'Enter A, B, C or D.');
    } else if (type === 'single' && letters.length > 1) {
      fail('Correct answer', 'A single-correct question has exactly one answer.', 'Keep one letter, or change the type to Multiple.');
    } else {
      correctKeys = letters;
    }
  }

  // Marks
  const defaults = exam && type ? markingOf(exam, type) : { correct: 4, wrong: -1 };
  let correct = defaults.correct;
  let wrong = defaults.wrong;
  const marksText = get('marks');
  if (marksText.length > 0) {
    const value = numberFrom(marksText);
    if (!Number.isFinite(value) || value <= 0) fail('Marks', `The value "${marksText}" is not a positive number.`, 'Enter a number such as 4.');
    else correct = value;
  }
  const negativeText = get('negative');
  if (negativeText.length > 0) {
    const value = numberFrom(negativeText);
    if (!Number.isFinite(value)) fail('Negative marks', `The value "${negativeText}" is not a number.`, 'Enter −1 or 1 as a number.');
    else wrong = value === 0 ? 0 : -Math.abs(value);
  }

  // Picture
  const imageText = get('image');
  let figure: QuestionInput['figure'];
  if (imageText.length > 0) {
    if (!IMAGE_URL.test(imageText)) {
      fail('Image URL', 'This is not a link to an image.', 'Use a link that starts with https:// and ends in .png, .jpg or .webp.');
    } else if (/\/(missing|404|not-found)\//i.test(imageText)) {
      // The demo has no network, so links with these words stand in for pages that do not exist.
      fail('Image URL', 'The image could not be loaded (404 not found).', 'Check the link, or upload the image in the editor.');
    } else {
      figure = { src: imageText, alt: `Figure for the ${topic ?? 'question'}` };
    }
  }

  if (errors.length > 0 || !exam || !subject || !topic || !type || !difficulty) return { errors };
  return {
    errors,
    question: {
      exam,
      subject,
      topic,
      type,
      difficulty,
      stem: stem.value,
      options: type === 'numerical' ? [] : options,
      correctKeys,
      ...(numericAnswer ? { numericAnswer } : {}),
      solution: solution.value,
      marking: { correct, wrong },
      ...(figure ? { figure } : {}),
    },
  };
}

const sameStem = (text: string): string => text.toLowerCase().replace(/\s+/g, ' ').trim();

interface Checked {
  totalRows: number;
  duplicateRows: number;
  errorRows: number;
  errors: ImportRowError[];
  valid: QuestionInput[];
}

/** Checks every row of a question sheet. Nothing is saved. */
export function checkQuestionSheet(rows: string[][]): Checked {
  const [header = [], ...body] = rows;
  const { index, missing } = headerIndex(header, questionColumns);
  if (missing.length > 0) {
    throw new ApiError(422, {
      code: 'IMPORT_COLUMNS_MISSING',
      message: `The sheet is missing ${missing.length === 1 ? 'this column' : 'these columns'}: ${missing.join(', ')}. Download the template to see the layout.`,
    });
  }

  const known = new Set(allQuestions().map((question) => sameStem(plainText(question.stem.html))));
  const errors: ImportRowError[] = [];
  const valid: QuestionInput[] = [];
  const failedRows = new Set<number>();
  let totalRows = 0;
  let duplicateRows = 0;

  body.forEach((cells, offset) => {
    if (cells.every((cell) => cell.trim().length === 0)) return;
    totalRows += 1;
    const rowNumber = offset + 2;
    const result = checkQuestionRow(cells, index, rowNumber);
    if (result.errors.length > 0 || !result.question) {
      errors.push(...result.errors);
      failedRows.add(rowNumber);
      return;
    }
    const key = sameStem(plainText(result.question.stem.html));
    if (known.has(key)) {
      duplicateRows += 1;
      return;
    }
    known.add(key);
    valid.push(result.question);
  });

  return { totalRows, duplicateRows, errorRows: failedRows.size, errors, valid };
}

// ------------------------------------------------------------------ Students

const studentColumns: Record<string, ColumnSpec> = {
  name: { label: 'Name', names: ['name', 'studentname', 'fullname'], required: true },
  email: { label: 'Email', names: ['email', 'gmail', 'emailaddress'], required: true },
  phone: { label: 'Phone', names: ['phone', 'mobile', 'phonenumber'], required: false },
  city: { label: 'City', names: ['city'], required: false },
  batch: { label: 'Batch', names: ['batch', 'batchname'], required: false },
};

interface StudentRowData {
  name: string;
  email: string;
  phone?: string;
  city?: string;
  batchId: string | null;
}

interface CheckedStudents extends Omit<Checked, 'valid'> {
  valid: StudentRowData[];
}

export function checkStudentSheet(rows: string[][]): CheckedStudents {
  const [header = [], ...body] = rows;
  const { index, missing } = headerIndex(header, studentColumns);
  if (missing.length > 0) {
    throw new ApiError(422, {
      code: 'IMPORT_COLUMNS_MISSING',
      message: `The sheet is missing ${missing.length === 1 ? 'this column' : 'these columns'}: ${missing.join(', ')}. Download the template to see the layout.`,
    });
  }

  const batches = listBatches().items;
  const known = new Set(allStudents().map((student) => student.email.toLowerCase()));
  const errors: ImportRowError[] = [];
  const valid: StudentRowData[] = [];
  const failedRows = new Set<number>();
  let totalRows = 0;
  let duplicateRows = 0;

  body.forEach((cells, offset) => {
    if (cells.every((cell) => cell.trim().length === 0)) return;
    totalRows += 1;
    const rowNumber = offset + 2;
    const get = (key: string): string => {
      const at = index[key];
      return at === undefined ? '' : (cells[at] ?? '').trim();
    };
    const before = errors.length;
    const fail = (column: string, message: string, fix: string): void => {
      errors.push({ row: rowNumber, column, message, fix });
    };

    const name = get('name');
    if (name.length < 2) fail('Name', 'The name is empty.', 'Enter the student’s full name.');

    const email = get('email').toLowerCase();
    if (email.length === 0) fail('Email', 'The email is empty.', 'Enter the Gmail address the student will sign in with.');
    else if (!isGmail(email)) fail('Email', `"${email}" is not a Gmail address.`, 'Students sign in with Google. Use an address that ends in @gmail.com.');

    const phone = get('phone');
    if (phone.length > 0 && !/^[6-9]\d{9}$/.test(phone.replace(/\s|-/g, ''))) fail('Phone', `"${phone}" is not a 10-digit mobile number.`, 'Enter 10 digits, for example 9822012345.');

    const batchText = get('batch');
    let batchId: string | null = null;
    if (batchText.length > 0) {
      const found = batches.find((batch) => batch.name.toLowerCase() === batchText.toLowerCase());
      if (found) batchId = found.id;
      else {
        const guess = didYouMean(batchText, batches.map((batch) => batch.name));
        fail('Batch', `Batch "${batchText}" does not exist.`, guess ? `Did you mean "${guess}"?` : 'Create the batch first, or leave this empty.');
      }
    }

    if (errors.length > before) {
      failedRows.add(rowNumber);
      return;
    }
    if (known.has(email)) {
      duplicateRows += 1;
      return;
    }
    known.add(email);
    valid.push({ name, email, ...(phone ? { phone: phone.replace(/\s|-/g, '') } : {}), ...(get('city') ? { city: get('city') } : {}), batchId });
  });

  return { totalRows, duplicateRows, errorRows: failedRows.size, errors, valid };
}

// ------------------------------------------------------------------ The two steps of an import

interface Pending {
  preview: ImportPreview;
  questions: QuestionInput[];
  students: StudentRowData[];
}

const pending = new Map<string, Pending>();
let counter = 0;

export async function previewImport(kind: ImportKind, file: File): Promise<ImportPreview> {
  if (file.size > 10 * 1024 * 1024) {
    throw new ApiError(413, { code: 'FILE_TOO_LARGE', message: 'This file is larger than 10 MB. Split it into smaller files and upload them one at a time.' });
  }
  const sheet = await readSheet(file);
  if (sheet.rows.length < 2) {
    throw new ApiError(422, { code: 'IMPORT_EMPTY', message: 'We could not find any rows in this file. The first row should be the column names, and the questions should start on row 2.' });
  }

  const checked = kind === 'questions' ? checkQuestionSheet(sheet.rows) : checkStudentSheet(sheet.rows);
  counter += 1;
  const preview: ImportPreview = {
    importId: `imp-${String(counter).padStart(4, '0')}`,
    kind,
    fileName: file.name,
    sheetName: sheet.sheetName,
    sizeBytes: file.size,
    totalRows: checked.totalRows,
    validRows: checked.valid.length,
    errorRows: checked.errorRows,
    duplicateRows: checked.duplicateRows,
    errors: checked.errors,
  };
  pending.set(preview.importId, {
    preview,
    questions: kind === 'questions' ? (checked.valid as QuestionInput[]) : [],
    students: kind === 'students' ? (checked.valid as StudentRowData[]) : [],
  });
  return preview;
}

function findPending(importId: string): Pending {
  const found = pending.get(importId);
  if (!found) {
    throw new ApiError(404, { code: 'IMPORT_EXPIRED', message: 'This upload is no longer available. Upload the file again.' });
  }
  return found;
}

export function confirmImport(importId: string, author: string): ImportResult {
  const { preview, questions, students } = findPending(importId);
  const imported = preview.kind === 'questions' ? addDrafts(questions, author) : addImportedStudents(students);
  overlay().lastImportErrorRows = preview.errorRows;
  persist();
  pending.delete(importId);
  return { imported, skipped: preview.errorRows + preview.duplicateRows };
}

export function cancelImport(importId: string): void {
  pending.delete(importId);
}

/** The rows that failed, as CSV text the person can open in Excel next to their sheet. */
export function errorReportCsv(importId: string): string {
  const { preview } = findPending(importId);
  return toCsv([['Row', 'Column', 'Problem', 'How to fix'], ...preview.errors.map((error) => [error.row, error.column, error.message, error.fix])]);
}

// ------------------------------------------------------------------ Templates and a sample file

const questionHeader = [
  'Exam',
  'Subject',
  'Topic',
  'Type',
  'Difficulty',
  'Question text',
  'Option A',
  'Option B',
  'Option C',
  'Option D',
  'Correct answer',
  'Numeric answer',
  'Tolerance',
  'Solution',
  'Marks',
  'Negative marks',
  'Image URL',
];

const studentHeader = ['Name', 'Email', 'Phone', 'City', 'Batch'];

export function templateCsv(kind: ImportKind): string {
  if (kind === 'students') {
    return toCsv([studentHeader, ['Aditi Deshpande', 'aditi.deshpande@gmail.com', '9822012345', 'Pune', 'JEE 2027 · Pune morning']]);
  }
  return toCsv([
    questionHeader,
    ['jee', 'Physics', 'Laws of Motion', 'single', 'medium', 'A block of mass $2$ kg is pulled with a force of $10$ N on a smooth floor. Its acceleration is:', '2 m/s²', '5 m/s²', '8 m/s²', '12 m/s²', 'B', '', '', 'Acceleration is force divided by mass: $a = \\frac{F}{m} = \\frac{10}{2} = 5$ m/s².', '', '', ''],
    ['jee', 'Mathematics', 'Quadratic Equations', 'numerical', 'easy', 'The sum of the roots of $x^2 - 7x + 12 = 0$ is', '', '', '', '', '', '7', '0', 'The sum of the roots is $-\\frac{b}{a} = 7$.', '4', '0', ''],
  ]);
}

/** Turns the HTML of a generated question back into the text a sheet holds: formulas between dollar signs. */
function sheetText(markup: string): string {
  return markup
    .replace(/<span data-latex="([^"]*)"><\/span>/g, (_, latex: string) => `$${latex.replace(/&quot;/g, '"').replace(/&lt;/g, '<').replace(/&amp;/g, '&')}$`)
    .replace(/<br\s*\/?>/g, '\n')
    .replace(/<sub>(.*?)<\/sub>/g, '_$1')
    .replace(/<sup>(.*?)<\/sup>/g, '^$1')
    .replace(/<[^>]+>/g, '')
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&');
}

/** Rows of a sample sheet that carry the eight mistakes on the design board, so the error report can be seen. */
const sampleMistakes = new Set([14, 27, 33, 41, 56, 63, 88, 97]);

/** A sheet of 120 new JEE Physics questions. Eight rows have a mistake, as on the design board. */
export function sampleQuestionsCsv(): string {
  const rows: string[][] = [];
  let variant = 9000;
  while (rows.length < 120) {
    const rowNumber = rows.length + 2;
    const raw = generate('jee', 'Physics', variant);
    variant += 1;
    // The rows with a mistake need four options to break, so they use single-answer questions.
    if (sampleMistakes.has(rowNumber) && raw.type !== 'single') continue;
    const cells = [
      'jee',
      raw.subject,
      raw.topic,
      raw.type,
      ['easy', 'medium', 'medium', 'hard'][variant % 4] ?? 'medium',
      // Teachers often number the questions in a sheet. It also keeps every sample question different from the ones in the bank.
      `${rowNumber - 1}. ${sheetText(raw.stem)}`,
      sheetText(raw.options[0] ?? ''),
      sheetText(raw.options[1] ?? ''),
      sheetText(raw.options[2] ?? ''),
      sheetText(raw.options[3] ?? ''),
      raw.correctKeys.join(','),
      raw.numeric ? String(raw.numeric.value) : '',
      raw.numeric ? String(raw.numeric.tolerance) : '',
      sheetText(raw.solution),
      '',
      '',
      '',
    ];
    const set = (name: string, value: string): void => {
      const at = questionHeader.indexOf(name);
      if (at >= 0) cells[at] = value;
    };
    switch (rowNumber) {
      case 14:
        set('Option C', '');
        break;
      case 27:
        set('Correct answer', 'E');
        break;
      case 33:
        set('Negative marks', 'minus one');
        break;
      case 41:
        set('Topic', 'Gravity');
        break;
      case 56:
        set('Question text', '55. The potential energy of a spring is $\\frac{1}{2 k x^2$ when it is stretched by $x$. What is its force constant for a stored energy of 8 J at 2 m?');
        break;
      case 63:
        set('Image URL', 'https://cdn.pariksha-demo.in/missing/figure-63.png');
        break;
      case 88:
        set('Difficulty', 'Tough');
        break;
      case 97:
        set('Type', 'multiple');
        set('Correct answer', '');
        break;
      default:
        break;
    }
    rows.push(cells);
  }
  return toCsv([questionHeader, ...rows]);
}
