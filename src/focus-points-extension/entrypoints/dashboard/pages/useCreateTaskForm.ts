import { useCallback, useRef, useState } from 'react';
import { useToast } from '@/components/Toast';
import { useAction } from '@/components/useAction';
import { createTask, estimateTask } from '@/lib/api/endpoints';
import {
  INITIAL_VALUES,
  subtasksFromEstimate,
  toRequest,
  validate,
  type CreateTaskValues,
  type DraftSubtask,
  type FormErrors,
} from '@/lib/tasks/createTaskForm';

export function useCreateTaskForm(onCreated: () => void) {
  const toast = useToast();
  const { run, isBusy } = useAction();
  const [values, setValues] = useState<CreateTaskValues>(INITIAL_VALUES);
  const [errors, setErrors] = useState<FormErrors>({});
  const [estimating, setEstimating] = useState(false);
  const counter = useRef(0);

  const nextKey = useCallback(() => `draft-${counter.current++}`, []);

  const set = useCallback(<K extends keyof CreateTaskValues>(field: K, value: CreateTaskValues[K]) => {
    setValues((current) => {
      const next = { ...current, [field]: value };
      // Wycena dotyczy konkretnego tytułu i opisu.
      if (field === 'title' || field === 'description') {
        next.estimate = null;
      }

      return next;
    });
  }, []);

  const updateSubtask = useCallback((key: string, change: Partial<DraftSubtask>) => {
    setValues((current) => ({
      ...current,
      subtasks: current.subtasks.map((subtask) => (subtask.key === key ? { ...subtask, ...change } : subtask)),
    }));
  }, []);

  const addSubtask = useCallback(() => {
    setValues((current) => ({
      ...current,
      subtasks: [...current.subtasks, { key: nextKey(), title: '', unit: 'points', value: 10 }],
    }));
  }, [nextKey]);

  const removeSubtask = useCallback((key: string) => {
    setValues((current) => ({ ...current, subtasks: current.subtasks.filter((subtask) => subtask.key !== key) }));
  }, []);

  const moveSubtask = useCallback((key: string, offset: -1 | 1) => {
    setValues((current) => {
      const subtasks = [...current.subtasks];
      const index = subtasks.findIndex((subtask) => subtask.key === key);
      const target = index + offset;
      if (index < 0 || target < 0 || target >= subtasks.length) {
        return current;
      }

      [subtasks[index], subtasks[target]] = [subtasks[target]!, subtasks[index]!];
      return { ...current, subtasks };
    });
  }, []);

  async function estimate() {
    if (!values.title.trim()) {
      setErrors({ title: 'Podaj tytuł, aby wycenić zadanie.' });
      return;
    }

    setEstimating(true);
    try {
      const result = await estimateTask({
        title: values.title.trim(),
        description: values.description.trim() || null,
        splitIntoSubtasks: values.splitIntoSubtasks,
      });
      setErrors({});
      setValues((current) => ({
        ...current,
        estimate: result,
        subtasks: current.splitIntoSubtasks ? subtasksFromEstimate(result, nextKey) : current.subtasks,
      }));
    } catch (error) {
      toast.show('error', error instanceof Error ? error.message : 'Wycena nie powiodła się.');
    } finally {
      setEstimating(false);
    }
  }

  async function submit() {
    const found = validate(values);
    setErrors(found);
    if (Object.keys(found).length > 0) {
      return;
    }

    const response = await run('create', () => createTask(toRequest(values)));
    if (response) {
      setValues(INITIAL_VALUES);
      onCreated();
    }
  }

  return { values, errors, set, updateSubtask, addSubtask, removeSubtask, moveSubtask, estimate, estimating, submit, submitting: isBusy };
}
