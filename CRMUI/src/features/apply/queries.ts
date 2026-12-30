import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { applyAsTeacher, approveApplication, getApplicationDocument, getMyApplication, listTeacherApplications, rejectApplication } from '@/api/teacherApplication.api';
import type { ApplyAsTeacherRequest, Id } from '@/types';

export const applicationKeys = {
  mine: ['teacher-application', 'mine'] as const,
  list: ['teacher-application', 'list'] as const,
};

export function useMyApplication(enabled: boolean) {
  return useQuery({ queryKey: applicationKeys.mine, queryFn: getMyApplication, enabled, refetchOnWindowFocus: true });
}

export function useApplyAsTeacher() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: ApplyAsTeacherRequest) => applyAsTeacher(request),
    onSuccess: (mine) => queryClient.setQueryData(applicationKeys.mine, mine),
  });
}

export function useTeacherApplications() {
  return useQuery({ queryKey: applicationKeys.list, queryFn: () => listTeacherApplications() });
}

export function useDecideApplication() {
  const queryClient = useQueryClient();
  // An approved person is staff from now on, so the staff list changes too.
  const refresh = (): Promise<unknown> => Promise.all([queryClient.invalidateQueries({ queryKey: applicationKeys.list }), queryClient.invalidateQueries({ queryKey: ['crm', 'staff'] })]);
  return {
    approve: useMutation({ mutationFn: ({ id, subjectIds }: { id: Id; subjectIds: Id[] }) => approveApplication(id, subjectIds), onSuccess: refresh }),
    reject: useMutation({ mutationFn: ({ id, note }: { id: Id; note: string }) => rejectApplication(id, note), onSuccess: refresh }),
  };
}

export function useOpenDocument() {
  return useMutation({ mutationFn: (id: Id) => getApplicationDocument(id), gcTime: 0 });
}
