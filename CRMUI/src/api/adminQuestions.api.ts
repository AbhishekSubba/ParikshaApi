import { env } from '@/config/env';
import { checklistFor } from '@/lib/questionRules';
import { allQuestions, bulkAction, findQuestion, listQuestions as listFromBank, saveQuestion as saveToBank } from '@/mocks/admin/bank';
import { taxonomy, topicsFor } from '@/mocks/admin/taxonomy';
import type {
  BulkQuestionRequest,
  BulkQuestionResult,
  QuestionBankPage,
  QuestionDetail,
  QuestionQuery,
  SaveQuestionRequest,
  TaxonomyExam,
} from '@/types';
import { requireStaff } from './adminGuard';
import { ApiError } from './errors';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * The exams, subjects and topics. Filters and the question editor read this.
 *
 * .NET: GET /api/v1/admin/taxonomy
 *   200: TaxonomyExam[]
 */
export async function getTaxonomy(): Promise<TaxonomyExam[]> {
  if (!env.useMockApi) return http.get<TaxonomyExam[]>('/admin/taxonomy');
  return simulate(() => {
    requireStaff();
    return taxonomy();
  });
}

/**
 * One page of the question bank, with the counts for the whole bank.
 *
 * .NET: GET /api/v1/admin/questions?exam=&subject=&topic=&type=&difficulty=&status=&search=&page=&pageSize=
 *   200: QuestionBankPage
 */
export async function listQuestions(query: QuestionQuery): Promise<QuestionBankPage> {
  if (!env.useMockApi) return http.get<QuestionBankPage>(withQuery('/admin/questions', query));
  return simulate(() => {
    requireStaff();
    return listFromBank(query);
  });
}

/**
 * One question, for the editor.
 *
 * .NET: GET /api/v1/admin/questions/{id}
 *   200: QuestionDetail
 *   404: { code: "QUESTION_NOT_FOUND" }
 */
export async function getQuestion(id: string): Promise<QuestionDetail> {
  if (!env.useMockApi) return http.get<QuestionDetail>(`/admin/questions/${encodeURIComponent(id)}`);
  return simulate(() => {
    requireStaff();
    const found = findQuestion(id);
    if (!found) {
      throw new ApiError(404, { code: 'QUESTION_NOT_FOUND', message: 'We could not find this question. It may have been removed.' });
    }
    return found;
  });
}

/** What the server checks before it saves. A draft needs a place in the bank. A published question must be complete. */
function checkQuestion(request: SaveQuestionRequest): void {
  const details: Record<string, string[]> = {};
  const { question } = request;
  if (!question.subject) details.subject = ['Choose a subject.'];
  if (!question.topic) details.topic = ['Choose a topic.'];
  else if (question.subject && !topicsFor(question.exam, question.subject).includes(question.topic)) {
    details.topic = [`"${question.topic}" is not a topic of ${question.subject}.`];
  }
  if (request.status === 'published') {
    const missing = checklistFor(question).filter((item) => !item.done);
    if (missing.length > 0) details.question = missing.map((item) => item.id);
  }
  if (Object.keys(details).length > 0) {
    throw new ApiError(422, {
      code: request.status === 'published' && details.question ? 'QUESTION_INCOMPLETE' : 'VALIDATION_FAILED',
      message: 'Some fields need your attention.',
      details,
    });
  }
}

/**
 * Saves a new question.
 *
 * .NET: POST /api/v1/admin/questions
 *   body:    SaveQuestionRequest
 *   201:     QuestionDetail
 *   422:     { code: "QUESTION_INCOMPLETE", details: { question: ["stem", "answer", ...] } }  when published too early
 */
export async function createQuestion(request: SaveQuestionRequest): Promise<QuestionDetail> {
  if (!env.useMockApi) return http.post<QuestionDetail>('/admin/questions', request);
  return simulate(
    () => {
      const user = requireStaff();
      checkQuestion(request);
      return saveToBank(null, request, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Saves changes to a question.
 *
 * .NET: PUT /api/v1/admin/questions/{id}
 *   body:    SaveQuestionRequest
 *   200:     QuestionDetail
 *   404:     { code: "QUESTION_NOT_FOUND" }
 *   422:     { code: "QUESTION_INCOMPLETE" | "VALIDATION_FAILED" }
 */
export async function updateQuestion(id: string, request: SaveQuestionRequest): Promise<QuestionDetail> {
  if (!env.useMockApi) return http.put<QuestionDetail>(`/admin/questions/${encodeURIComponent(id)}`, request);
  return simulate(
    () => {
      const user = requireStaff();
      if (!findQuestion(id)) {
        throw new ApiError(404, { code: 'QUESTION_NOT_FOUND', message: 'We could not find this question. It may have been removed.' });
      }
      checkQuestion(request);
      return saveToBank(id, request, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Archives, duplicates or moves several questions at once.
 *
 * .NET: POST /api/v1/admin/questions/bulk
 *   body:    BulkQuestionRequest
 *   200:     BulkQuestionResult
 */
export async function bulkQuestions(request: BulkQuestionRequest): Promise<BulkQuestionResult> {
  if (!env.useMockApi) return http.post<BulkQuestionResult>('/admin/questions/bulk', request);
  return simulate(
    () => {
      const user = requireStaff();
      if (request.ids.length === 0) {
        throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Choose at least one question.' });
      }
      if (request.action === 'change-topic') {
        const first = allQuestions().find((question) => question.id === request.ids[0]);
        if (!first || !request.subject || !request.topic || !topicsFor(first.exam, request.subject).includes(request.topic)) {
          throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Choose a subject and a topic from the list.', details: { topic: ['Choose a topic.'] } });
        }
      }
      return bulkAction(request, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}
