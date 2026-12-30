import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { bulkQuestions, createQuestion, getQuestion, getTaxonomy, listQuestions, updateQuestion } from '@/api/adminQuestions.api';
import { cancelImport, confirmImport, getErrorReport, getImportTemplate, getSampleSheet, uploadImport } from '@/api/adminImport.api';
import { addQuestionsToTest, createTest, getTest, listSeriesOptions, listTests, approveTest, closeTest, getMyTestSubjects, publishTest, requestTestChanges, submitTest, updateTest } from '@/api/adminTests.api';
import { createCoupon, createSeries, getAdminSeries, updatePricing, updateSeries } from '@/api/adminSeries.api';
import { addStudent, addStudentsToBatch, createBatch, exportStudents, getBatch, listBatches, listStudents } from '@/api/adminPeople.api';
import { getAdminDashboard, getTestAnalytics, listAnalyticsTests } from '@/api/adminInsights.api';
import { publicKeys } from '@/features/public/queries';
import type {
  AddStudentRequest,
  AddStudentsToBatchRequest,
  AnalyticsQuery,
  BulkQuestionRequest,
  CreateBatchRequest,
  CreateCouponRequest,
  CreateSeriesRequest,
  ImportKind,
  PublishTestRequest,
  QuestionQuery,
  SaveQuestionRequest,
  SaveTestRequest,
  StudentQuery,
  TestDetail,
  TestListQuery,
  UpdatePricingRequest,
  UpdateSeriesRequest,
} from '@/types';

export const adminKeys = {
  dashboard: ['admin', 'dashboard'] as const,
  taxonomy: ['admin', 'taxonomy'] as const,
  questions: ['admin', 'questions'] as const,
  questionPage: (query: QuestionQuery) => ['admin', 'questions', 'page', query] as const,
  question: (id: string) => ['admin', 'questions', 'one', id] as const,
  tests: ['admin', 'tests'] as const,
  myTestSubjects: ['admin', 'my-test-subjects'] as const,
  testPage: (query: TestListQuery) => ['admin', 'tests', 'page', query] as const,
  test: (id: string) => ['admin', 'tests', 'one', id] as const,
  seriesOptions: ['admin', 'series', 'options'] as const,
  series: ['admin', 'series'] as const,
  students: ['admin', 'students'] as const,
  studentPage: (query: StudentQuery) => ['admin', 'students', 'page', query] as const,
  batches: ['admin', 'batches'] as const,
  batch: (id: string) => ['admin', 'batches', 'one', id] as const,
  analyticsTests: ['admin', 'analytics', 'tests'] as const,
  analytics: (query: AnalyticsQuery) => ['admin', 'analytics', query] as const,
};

// ------------------------------------------------------------------ Reading

export function useAdminDashboard() {
  return useQuery({ queryKey: adminKeys.dashboard, queryFn: getAdminDashboard });
}

/** The topics change only when the institute adds one, so they are kept for a while. */
export function useTaxonomy() {
  return useQuery({ queryKey: adminKeys.taxonomy, queryFn: getTaxonomy, staleTime: 10 * 60_000 });
}

/** A page of the bank. The old page stays on screen while the next one loads, so the table does not flash. */
export function useQuestionPage(query: QuestionQuery) {
  return useQuery({ queryKey: adminKeys.questionPage(query), queryFn: () => listQuestions(query), placeholderData: keepPreviousData });
}

export function useQuestion(id: string | undefined) {
  return useQuery({
    queryKey: adminKeys.question(id ?? ''),
    queryFn: () => getQuestion(id ?? ''),
    enabled: Boolean(id),
    retry: false,
    // The editor holds the form. A refetch behind it must not replace what the teacher is typing.
    refetchOnWindowFocus: false,
    staleTime: 60_000,
  });
}

export function useTestPage(query: TestListQuery) {
  return useQuery({ queryKey: adminKeys.testPage(query), queryFn: () => listTests(query), placeholderData: keepPreviousData });
}

export function useTest(id: string | undefined) {
  return useQuery({
    queryKey: adminKeys.test(id ?? ''),
    queryFn: () => getTest(id ?? ''),
    enabled: Boolean(id),
    retry: false,
    refetchOnWindowFocus: false,
    staleTime: 60_000,
  });
}

export function useSeriesOptions() {
  return useQuery({ queryKey: adminKeys.seriesOptions, queryFn: listSeriesOptions, staleTime: 5 * 60_000 });
}

export function useAdminSeries() {
  return useQuery({ queryKey: adminKeys.series, queryFn: getAdminSeries });
}

export function useStudentPage(query: StudentQuery) {
  return useQuery({ queryKey: adminKeys.studentPage(query), queryFn: () => listStudents(query), placeholderData: keepPreviousData });
}

export function useBatches() {
  return useQuery({ queryKey: adminKeys.batches, queryFn: listBatches });
}

export function useBatch(id: string | undefined) {
  return useQuery({ queryKey: adminKeys.batch(id ?? ''), queryFn: () => getBatch(id ?? ''), enabled: Boolean(id), retry: false });
}

export function useAnalyticsTests() {
  return useQuery({ queryKey: adminKeys.analyticsTests, queryFn: listAnalyticsTests });
}

export function useTestAnalytics(query: AnalyticsQuery | undefined) {
  return useQuery({
    queryKey: adminKeys.analytics(query ?? { testId: '' }),
    queryFn: () => getTestAnalytics(query ?? { testId: '' }),
    enabled: Boolean(query?.testId),
    retry: false,
    placeholderData: keepPreviousData,
  });
}

// ------------------------------------------------------------------ Questions

/** Anything that changes the bank also changes the counts on the dashboard, so both are read again. */
function useRefreshBank() {
  const queryClient = useQueryClient();
  return async (): Promise<void> => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.questions }),
      queryClient.invalidateQueries({ queryKey: adminKeys.dashboard }),
      queryClient.invalidateQueries({ queryKey: adminKeys.tests }),
    ]);
  };
}

export function useCreateQuestion() {
  const refresh = useRefreshBank();
  return useMutation({ mutationFn: (request: SaveQuestionRequest) => createQuestion(request), onSuccess: refresh });
}

export function useUpdateQuestion(id: string) {
  const refresh = useRefreshBank();
  return useMutation({ mutationFn: (request: SaveQuestionRequest) => updateQuestion(id, request), onSuccess: refresh });
}

export function useBulkQuestions() {
  const refresh = useRefreshBank();
  return useMutation({ mutationFn: (request: BulkQuestionRequest) => bulkQuestions(request), onSuccess: refresh });
}

// ------------------------------------------------------------------ Imports

export function useUploadImport() {
  return useMutation({ mutationFn: ({ kind, file }: { kind: ImportKind; file: File }) => uploadImport(kind, file) });
}

export function useConfirmImport() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (importId: string) => confirmImport(importId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: adminKeys.questions }),
        queryClient.invalidateQueries({ queryKey: adminKeys.students }),
        queryClient.invalidateQueries({ queryKey: adminKeys.dashboard }),
      ]);
    },
  });
}

export function useCancelImport() {
  return useMutation({ mutationFn: (importId: string) => cancelImport(importId) });
}

export function useImportTemplate() {
  return useMutation({ mutationFn: (kind: ImportKind) => getImportTemplate(kind) });
}

export function useErrorReport() {
  return useMutation({ mutationFn: (importId: string) => getErrorReport(importId) });
}

/** Demo only: a ready sheet with a few mistakes in it, so the whole import can be tried without a file. */
export function useSampleSheet() {
  return useMutation({ mutationFn: () => getSampleSheet() });
}

// ------------------------------------------------------------------ Tests

function useRefreshTests() {
  const queryClient = useQueryClient();
  return async (): Promise<void> => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.tests }),
      queryClient.invalidateQueries({ queryKey: adminKeys.dashboard }),
      queryClient.invalidateQueries({ queryKey: adminKeys.series }),
      queryClient.invalidateQueries({ queryKey: adminKeys.analyticsTests }),
    ]);
  };
}

export function useCreateTest() {
  const refresh = useRefreshTests();
  return useMutation({ mutationFn: (request: SaveTestRequest) => createTest(request), onSuccess: refresh });
}

export function useUpdateTest(id: string) {
  const refresh = useRefreshTests();
  return useMutation({ mutationFn: (request: SaveTestRequest) => updateTest(id, request), onSuccess: refresh });
}

/** The steps from draft to live. Each one answers with the test as it stands now. */
export function useTestSteps(id: string) {
  const queryClient = useQueryClient();
  const refresh = async (saved: TestDetail): Promise<void> => {
    queryClient.setQueryData(adminKeys.test(saved.id), saved);
    await Promise.all([queryClient.invalidateQueries({ queryKey: adminKeys.tests }), queryClient.invalidateQueries({ queryKey: adminKeys.dashboard })]);
  };
  return {
    submit: useMutation({ mutationFn: (testId: string) => submitTest(testId), onSuccess: refresh }),
    approve: useMutation({ mutationFn: (submittedAt: string | null) => approveTest(id, submittedAt), onSuccess: refresh }),
    requestChanges: useMutation({ mutationFn: (note: string) => requestTestChanges(id, note), onSuccess: refresh }),
    publish: useMutation({ mutationFn: (request: PublishTestRequest) => publishTest(id, request), onSuccess: refresh }),
    close: useMutation({ mutationFn: () => closeTest(id), onSuccess: refresh }),
  };
}

/** What the signed-in person may make tests of. */
export function useMyTestSubjects() {
  return useQuery({ queryKey: adminKeys.myTestSubjects, queryFn: getMyTestSubjects, staleTime: 60_000 });
}

export function useAddQuestionsToTest() {
  const refresh = useRefreshTests();
  return useMutation({
    mutationFn: ({ testId, questionIds }: { testId: string; questionIds: string[] }) => addQuestionsToTest(testId, { questionIds }),
    onSuccess: refresh,
  });
}

// ------------------------------------------------------------------ Series

/** The public pages show the price and the status, so they are read again after a change. */
function useRefreshSeries() {
  const queryClient = useQueryClient();
  return async (): Promise<void> => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.series }),
      queryClient.invalidateQueries({ queryKey: adminKeys.tests }),
      queryClient.invalidateQueries({ queryKey: publicKeys.series }),
    ]);
  };
}

export function useCreateSeries() {
  const refresh = useRefreshSeries();
  return useMutation({ mutationFn: (request: CreateSeriesRequest) => createSeries(request), onSuccess: refresh });
}

export function useUpdateSeries(id: string) {
  const refresh = useRefreshSeries();
  return useMutation({ mutationFn: (request: UpdateSeriesRequest) => updateSeries(id, request), onSuccess: refresh });
}

export function useUpdatePricing(id: string) {
  const refresh = useRefreshSeries();
  return useMutation({ mutationFn: (request: UpdatePricingRequest) => updatePricing(id, request), onSuccess: refresh });
}

export function useCreateCoupon(id: string) {
  const refresh = useRefreshSeries();
  return useMutation({ mutationFn: (request: CreateCouponRequest) => createCoupon(id, request), onSuccess: refresh });
}

// ------------------------------------------------------------------ Students and batches

function useRefreshPeople() {
  const queryClient = useQueryClient();
  return async (): Promise<void> => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: adminKeys.students }),
      queryClient.invalidateQueries({ queryKey: adminKeys.batches }),
      queryClient.invalidateQueries({ queryKey: adminKeys.dashboard }),
    ]);
  };
}

/** Every student that matches the filters, as CSV text. */
export function useExportStudents() {
  return useMutation({ mutationFn: (query: StudentQuery) => exportStudents(query) });
}

export function useAddStudent() {
  const refresh = useRefreshPeople();
  return useMutation({ mutationFn: (request: AddStudentRequest) => addStudent(request), onSuccess: refresh });
}

export function useCreateBatch() {
  const refresh = useRefreshPeople();
  return useMutation({ mutationFn: (request: CreateBatchRequest) => createBatch(request), onSuccess: refresh });
}

export function useAddStudentsToBatch(id: string) {
  const refresh = useRefreshPeople();
  return useMutation({ mutationFn: (request: AddStudentsToBatchRequest) => addStudentsToBatch(id, request), onSuccess: refresh });
}
