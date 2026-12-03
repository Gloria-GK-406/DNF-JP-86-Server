import { Checkbox, Select } from 'antd';
import { jobName } from '../format';
import { Field } from '../ui';
import type { ParameterEditorProps } from './eventModels';

type LuckyCharacterSettings = { allJobs: boolean; jobs: number[] };
const jobOptions = Array.from({ length: 14 }, (_, job) => ({ value: job, label: jobName(job) }));

export function initialLuckyCharacter(parameters: unknown): LuckyCharacterSettings {
  return (parameters as LuckyCharacterSettings | null | undefined) ?? { allJobs: true, jobs: [] };
}

export function prepareLuckyCharacter(value: unknown) {
  const { allJobs, jobs } = value as LuckyCharacterSettings;
  if (!allJobs && jobs.length === 0) return { error: '请选择至少一个幸运职业。' };
  return { value: { allJobs, jobs: allJobs ? [] : jobs } };
}

export function LuckyCharacterParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const settings = value as LuckyCharacterSettings;
  return <Field label="幸运职业" htmlFor="lucky-character-jobs">
    <Checkbox checked={settings.allJobs} disabled={disabled}
      onChange={e => onChange({ ...settings, allJobs: e.target.checked })}>全职业</Checkbox>
    <Select id="lucky-character-jobs" mode="multiple" disabled={disabled || settings.allJobs}
      options={jobOptions} value={settings.jobs} onChange={jobs => onChange({ ...settings, jobs })} />
  </Field>;
}
