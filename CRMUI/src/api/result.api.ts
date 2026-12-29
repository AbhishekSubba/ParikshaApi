import { env } from '@/config/env';
import { resultFor } from '@/mocks/result';
import type { ReportIssueRequest, ResultReport } from '@/types';
import { ApiError } from './errors';
import { http } from './http';
import { simulate } from './mock';
import { currentUser } from './session';

/**
 * The full report of one submitted attempt: score, rank, sections, topics and every question with its solution.
 * The right answers and solutions are sent only from here, and only after the attempt has been submitted.
 *
 * .NET: GET /api/v1/attempts/{attemptId}/result
 *   200: ResultReport
 *   404: RESULT_NOT_FOUND   the attempt does not exist, or it belongs to someone else
 *   409: NOT_SUBMITTED      the attempt is still running
 */
export async function getResult(attemptId: string): Promise<ResultReport> {
  if (!env.useMockApi) return http.get<ResultReport>(`/attempts/${encodeURIComponent(attemptId)}/result`);
  return simulate(
    () => {
      currentUser();
      return resultFor(attemptId);
    },
    { minMs: 400, maxMs: 900 },
  );
}

/**
 * Tells the institute that a question or its solution looks wrong. The teacher team reads these in the question bank.
 *
 * .NET: POST /api/v1/attempts/{attemptId}/questions/{questionId}/issues
 *   body: ReportIssueRequest
 *   204: no body
 *   404: QUESTION_NOT_IN_ATTEMPT
 *   422: { code: "VALIDATION", details: { note: [...] } }
 */
export async function reportQuestionIssue(attemptId: string, questionId: string, request: ReportIssueRequest): Promise<void> {
  if (!env.useMockApi) {
    return http.post<void>(`/attempts/${encodeURIComponent(attemptId)}/questions/${encodeURIComponent(questionId)}/issues`, request);
  }
  return simulate(() => {
    currentUser();
    const report = resultFor(attemptId);
    if (!report.questions.some((question) => question.id === questionId)) {
      throw new ApiError(404, { code: 'QUESTION_NOT_IN_ATTEMPT', message: 'That question is not part of this attempt.' });
    }
    if (request.note.trim().length < 10) {
      throw new ApiError(422, {
        code: 'VALIDATION',
        message: 'Please describe the problem in a few words.',
        details: { note: ['Write at least 10 characters.'] },
      });
    }
  });
}
