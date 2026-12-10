import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

const fields = [
  { key: 'durationSeconds', label: '委托时限（秒）', min: 10, max: 86400, fallback: 86400 },
  { key: 'minimumLevel', label: '最低等级', min: 1, max: 86, fallback: 1 },
  { key: 'drawProbabilityPercent', label: '每日抽中概率（%）', min: 0, max: 100, fallback: 5 },
  { key: 'welcomeItemId', label: '初始礼道具 ID', min: 1, max: 2147483647, fallback: 7833 },
  { key: 'completionItemId', label: '完成礼道具 ID', min: 1, max: 2147483647, fallback: 7834 },
] as const;

type Key = typeof fields[number]['key'];
type Parameters = Record<Key, number | null>;

export function initialSeriaCommission(parameters: unknown): Parameters {
  const saved = parameters as Partial<Parameters> | null | undefined;
  return {
    durationSeconds: saved?.durationSeconds ?? fields[0].fallback,
    minimumLevel: saved?.minimumLevel ?? fields[1].fallback,
    drawProbabilityPercent: saved?.drawProbabilityPercent ?? fields[2].fallback,
    welcomeItemId: saved?.welcomeItemId ?? fields[3].fallback,
    completionItemId: saved?.completionItemId ?? fields[4].fallback,
  };
}

export function prepareSeriaCommission(value: unknown) {
  const parameters = value as Parameters;
  for (const { key, label, min, max } of fields) {
    const number = parameters[key];
    if (number === null || !Number.isInteger(number) || number < min || number > max)
      return { error: `${label}须为 ${min} 至 ${max} 之间的整数。` };
  }
  return { value: parameters };
}

export function SeriaCommissionParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const parameters = value as Parameters;
  return <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12 }}>
    {fields.map(({ key, label, min, max }) =>
      <label key={key} className="small" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
        {label}
        <InputNumber aria-label={label} size="small" min={min} max={max} precision={0}
          disabled={disabled} value={parameters[key]} onChange={number => onChange({ ...parameters, [key]: number })} />
      </label>)}
  </div>;
}
