import type {
  AttemptAnswer,
  Bookmark,
  Question,
  QuestionLanguage,
  QuestionOutcome,
  ResultReport,
  ResultSection,
  ResultTopic,
  ReviewQuestion,
  StudentTest,
  SubmitReason,
} from '@/types';
import { ApiError } from '@/api/errors';
import { estimatePercentile, markQuestion, PARTIAL_PER_OPTION } from './grading';
import { addBookmarkToStore, bookmarksNow } from './bookmarks';
import { findAttempt } from './attempt';
import { paperFor, type Paper } from './papers';
import { localize } from './papers/language';
import { synthesizeAttempt, textSeed, type KnownOutcome, type OutcomePlan } from './pastAttempts';
import { buildEnrolled, initialBookmarks, studentTests } from './student';
import { plainText } from './text';

const MINUTE = 60_000;
const ALL_INDIA_FULL = 18_452;
const ALL_INDIA_CHAPTER = 6_120;

/** What the result needs from an attempt, whether the student just took it or took it weeks ago. */
interface Source {
  test: StudentTest;
  paper: Paper;
  language: QuestionLanguage;
  startedAt: string;
  submittedAt: string;
  reason: SubmitReason;
  tabSwitchCount: number;
  timeTakenSeconds: number;
  answers: AttemptAnswer[];
  percentile?: number;
}

// ---------------------------------------------------------------- Tests taken earlier

/** Full Test 07 matches the design: 52 right, 14 wrong and 9 skipped, split across the three subjects. */
const TEST_07_PLAN: OutcomePlan[] = [
  { correct: 14, wrong: 6, skipped: 5 },
  { correct: 20, wrong: 3, skipped: 2 },
  { correct: 18, wrong: 5, skipped: 2 },
];
const TEST_07_BATCH_AVERAGE = [44, 58, 49];
const TEST_07_SECONDS = 2 * 3600 + 52 * 60;

const sameWord = (a: string, b: string): boolean => {
  const clean = (text: string): string => text.toLowerCase().replace(/^maths$/, 'mathematics');
  return clean(a) === clean(b);
};

/** A saved bookmark belongs to a question only when the test, the number, the subject and the topic all agree. */
function bookmarkFits(bookmark: Bookmark, testName: string, question: Question, number: number): boolean {
  return bookmark.source === `${testName} · Q${number}` && sameWord(bookmark.subject, question.subject) && sameWord(bookmark.topic, question.topic);
}

/** Outcomes the demo already shows on the Bookmarks screen. The review must agree with them. */
function knownFromBookmarks(testName: string, paper: Paper): Map<string, KnownOutcome> {
  const known = new Map<string, KnownOutcome>();
  paper.questions.forEach((question, index) => {
    const bookmark = initialBookmarks.find((candidate) => bookmarkFits(candidate, testName, question, index + 1));
    // A wrong numerical answer loses no marks, so only questions that lose marks can be "wrong" here.
    if (bookmark && (bookmark.outcome !== 'wrong' || question.marking.wrong < 0)) known.set(question.id, bookmark.outcome);
  });
  return known;
}

function pastSource(test: StudentTest, paper: Paper): Source {
  const seed = textSeed(test.id);
  const is07 = test.id === 'jm-t07';
  const totalSeconds = is07 ? TEST_07_SECONDS : Math.round(test.durationMinutes * 60 * (0.9 + (seed % 9) / 100));
  const startedAt = new Date(Date.parse(test.opensAt) + 2 * MINUTE).toISOString();
  return {
    test,
    paper,
    language: 'en',
    startedAt,
    submittedAt: new Date(Date.parse(startedAt) + totalSeconds * 1000).toISOString(),
    reason: 'student',
    tabSwitchCount: seed % 4 === 0 ? 1 : 0,
    timeTakenSeconds: totalSeconds,
    answers: synthesizeAttempt({
      paper,
      targetScore: test.score ?? 0,
      totalSeconds,
      seed,
      plan: is07 ? TEST_07_PLAN : undefined,
      known: knownFromBookmarks(test.name, paper),
    }),
    percentile: test.percentile,
  };
}

function sourceFor(attemptId: string): Source {
  const stored = findAttempt(attemptId);
  if (stored) {
    const test = studentTests.find((candidate) => candidate.id === stored.testId);
    const paper = paperFor(stored.testId);
    if (!test || !paper) throw new ApiError(404, { code: 'RESULT_NOT_FOUND', message: 'We could not find that result.' });
    if (!stored.submittedAt) throw new ApiError(409, { code: 'NOT_SUBMITTED', message: 'This test is still running.' });
    const seconds = Math.round((Date.parse(stored.submittedAt) - Date.parse(stored.startedAt)) / 1000);
    return {
      test,
      paper,
      language: stored.language,
      startedAt: stored.startedAt,
      submittedAt: stored.submittedAt,
      reason: stored.submitReason ?? 'student',
      tabSwitchCount: stored.tabSwitchCount,
      timeTakenSeconds: Math.min(seconds, test.durationMinutes * 60),
      answers: Object.values(stored.answers),
      percentile: stored.percentile,
    };
  }

  const earlier = studentTests.find((candidate) => candidate.attemptId === attemptId && candidate.status === 'completed');
  const paper = earlier ? paperFor(earlier.id) : undefined;
  if (!earlier || !paper) throw new ApiError(404, { code: 'RESULT_NOT_FOUND', message: 'We could not find that result.' });
  return pastSource(earlier, paper);
}

// ---------------------------------------------------------------- The report

function topicsOf(questions: ReviewQuestion[]): ResultTopic[] {
  const groups = new Map<string, ResultTopic>();
  for (const question of questions) {
    const key = `${question.subject}|${question.topic}`;
    const group = groups.get(key) ?? { subject: question.subject, topic: question.topic, correct: 0, total: 0, accuracy: 0 };
    group.total += 1;
    if (question.outcome === 'correct') group.correct += 1;
    groups.set(key, group);
  }
  return [...groups.values()].map((group) => ({ ...group, accuracy: Math.round((group.correct / group.total) * 1000) / 10 }));
}

/** Three topics that pass the test. Topics with three or more questions come first, so one lucky guess is not a "strength". */
function pickTopics(topics: ResultTopic[], passes: (topic: ResultTopic) => boolean, order: (a: ResultTopic, b: ResultTopic) => number): ResultTopic[] {
  const candidates = topics.filter(passes).sort((a, b) => order(a, b) || b.total - a.total || a.topic.localeCompare(b.topic));
  const solid = candidates.filter((topic) => topic.total >= 3);
  const thin = candidates.filter((topic) => topic.total === 2);
  return [...solid, ...thin].slice(0, 3);
}

const strongest = (topics: ResultTopic[]): ResultTopic[] => pickTopics(topics, (topic) => topic.accuracy >= 75, (a, b) => b.accuracy - a.accuracy);
const weakest = (topics: ResultTopic[]): ResultTopic[] => pickTopics(topics, (topic) => topic.accuracy <= 60, (a, b) => a.accuracy - b.accuracy);

function batchAverages(source: Source, maxima: number[]): number[] {
  if (source.test.id === 'jm-t07') return TEST_07_BATCH_AVERAGE.map((value, index) => Math.min(value, maxima[index] ?? value));
  const seed = textSeed(source.test.id);
  return maxima.map((maximum, index) => Math.round(maximum * (0.34 + 0.02 * (((seed >> index) + index * 3) % 8))));
}

export function resultFor(attemptId: string): ResultReport {
  const source = sourceFor(attemptId);
  const { test, paper } = source;
  const answers = new Map(source.answers.map((answer) => [answer.questionId, answer]));
  const sectionOf = new Map(paper.sections.flatMap((section) => section.questionIds.map((id) => [id, section.id] as const)));
  const saved = bookmarksNow();

  const questions: ReviewQuestion[] = paper.questions.map((question, index) => {
    const number = index + 1;
    const answer = answers.get(question.id);
    const { outcome, marks } = markQuestion(question, answer);
    const text = localize(question, source.language);
    const bookmark = saved.find((candidate) => candidate.questionId === question.id || bookmarkFits(candidate, test.name, question, number));
    return {
      id: question.id,
      number,
      sectionId: sectionOf.get(question.id) ?? '',
      subject: question.subject,
      topic: question.topic,
      type: question.type,
      difficulty: question.difficulty,
      marking: { ...question.marking, partialPerOption: question.type === 'multiple' ? PARTIAL_PER_OPTION : undefined },
      stem: text.stem,
      options: text.options,
      passageId: question.passageId,
      figure: question.figure,
      language: text.language,
      correctKeys: question.correctKeys,
      numericAnswer: question.numericAnswer,
      solution: text.solution,
      yourKeys: answer?.selectedKeys ?? [],
      yourNumeric: answer?.numericText ?? '',
      outcome,
      marks,
      timeSeconds: answer?.timeSpentSeconds ?? 0,
      bookmarkId: bookmark?.id,
    };
  });

  const count = (outcome: QuestionOutcome, list: ReviewQuestion[] = questions): number => list.filter((question) => question.outcome === outcome).length;
  const score = questions.reduce((total, question) => total + question.marks, 0);
  const maxScore = questions.reduce((total, question) => total + question.marking.correct, 0);

  const maxima = paper.sections.map((section) =>
    questions.filter((question) => question.sectionId === section.id).reduce((total, question) => total + question.marking.correct, 0),
  );
  const averages = batchAverages(source, maxima);
  const sections: ResultSection[] = paper.sections.map((section, index) => {
    const own = questions.filter((question) => question.sectionId === section.id);
    return {
      id: section.id,
      name: section.name,
      score: own.reduce((total, question) => total + question.marks, 0),
      maxScore: maxima[index] ?? 0,
      batchAverage: averages[index] ?? 0,
      correct: count('correct', own),
      partial: count('partial', own),
      wrong: count('wrong', own),
      skipped: count('skipped', own),
      timeSeconds: own.reduce((total, question) => total + question.timeSeconds, 0),
    };
  });

  const correct = count('correct');
  const partial = count('partial');
  const wrong = count('wrong');
  const attempted = correct + partial + wrong;
  const percentile = source.percentile ?? estimatePercentile(score, maxScore);
  const totalStudents = test.kind === 'full' ? ALL_INDIA_FULL : ALL_INDIA_CHAPTER;
  const topics = topicsOf(questions);
  const series = buildEnrolled().find((candidate) => candidate.id === test.seriesId);

  return {
    attemptId,
    testId: test.id,
    testName: test.name,
    seriesId: test.seriesId,
    seriesLabel: test.seriesLabel,
    seriesName: series?.name ?? test.seriesLabel,
    startedAt: source.startedAt,
    submittedAt: source.submittedAt,
    submitReason: source.reason,
    tabSwitchCount: source.tabSwitchCount,
    durationMinutes: test.durationMinutes,
    timeTakenSeconds: source.timeTakenSeconds,
    score,
    maxScore,
    marksGained: questions.reduce((total, question) => total + Math.max(0, question.marks), 0),
    marksLost: questions.reduce((total, question) => total + Math.max(0, -question.marks), 0),
    rank: Math.max(1, Math.round((1 - percentile / 100) * totalStudents)),
    totalStudents,
    percentile,
    accuracy: attempted === 0 ? 0 : Math.round((correct / attempted) * 1000) / 10,
    totalQuestions: questions.length,
    attempted,
    correct,
    partial,
    wrong,
    skipped: count('skipped'),
    sections,
    strongTopics: strongest(topics),
    weakTopics: weakest(topics),
    questions,
    passages: paper.passages,
  };
}

// ---------------------------------------------------------------- Bookmarks from a result

/** What a saved question looks like on the Bookmarks screen. */
function bookmarkFromReview(attemptId: string, questionId: string): Bookmark {
  const report = resultFor(attemptId);
  const question = report.questions.find((candidate) => candidate.id === questionId);
  if (!question) throw new ApiError(404, { code: 'QUESTION_NOT_IN_ATTEMPT', message: 'That question is not part of this test.' });

  const rightOptions = question.options.filter((option) => question.correctKeys.includes(option.key)).map((option) => `(${option.key}) ${plainText(option.text.html)}`);
  const preview = plainText(question.stem.html);
  return {
    id: `bm-${Date.now().toString(36)}`,
    questionId: question.id,
    subject: question.subject,
    topic: question.topic,
    stemPreview: preview.length > 160 ? `${preview.slice(0, 157)}…` : preview,
    source: `${report.testName} · Q${question.number}`,
    outcome: question.outcome === 'skipped' ? 'skipped' : question.outcome === 'correct' ? 'correct' : 'wrong',
    correctAnswer: question.type === 'numerical' ? String(question.numericAnswer?.value ?? '') : rightOptions.join(', '),
    solution: plainText(question.solution.html),
  };
}

/** Saves a question from a result. A question that is already saved comes back as it is, with no second copy. */
export function bookmarkQuestion(attemptId: string, questionId: string): Bookmark {
  const question = resultFor(attemptId).questions.find((candidate) => candidate.id === questionId);
  const existing = question?.bookmarkId ? bookmarksNow().find((bookmark) => bookmark.id === question.bookmarkId) : undefined;
  return existing ?? addBookmarkToStore(bookmarkFromReview(attemptId, questionId));
}
