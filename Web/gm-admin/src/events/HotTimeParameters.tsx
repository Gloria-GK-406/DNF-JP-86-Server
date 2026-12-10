import { Checkbox, InputNumber } from 'antd';
import { Field } from '../ui';
import type { ParameterEditorProps } from './eventModels';

type Stage = { threshold: number; experiencePercent: number; restore: number };
type Settings = { limit: number; attributeBuffs: boolean; nativeProgress?: boolean; stages: Stage[] };

export function hotTimeParameters(value: unknown) {
  const settings = value as Settings;
  const whole = (number: number) => Number.isInteger(number);
  if (!whole(settings.limit) || settings.limit <= 0 || settings.limit > (settings.nativeProgress ? 65534 : 65535) || settings.stages.length !== 5
    || settings.stages.some((stage, index, stages) => !whole(stage.threshold)
      || stage.threshold <= (stages[index - 1]?.threshold ?? 0) || stage.threshold > settings.limit
      || !whole(stage.experiencePercent) || stage.experiencePercent < 0 || stage.experiencePercent > 1000
      || !whole(stage.restore) || stage.restore < 0 || stage.restore > stage.threshold)) {
    return { error: '请输入五个递增的疲劳阈值，同时核对上限、经验倍率和恢复量。' };
  }
  return { value: settings };
}

export function HotTimeParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const settings = value as Settings;
  const fields: { key: keyof Stage; label: string; min: number; max: number }[] = [
    { key: 'threshold', label: '疲劳阈值', min: 1, max: settings.limit },
    { key: 'experiencePercent', label: '通关经验加成 (%)', min: 0, max: 1000 },
    { key: 'restore', label: '疲劳恢复', min: 0, max: 65535 },
  ];
  return <>
    <Field label="累计疲劳上限" htmlFor="hot-time-limit">
      <InputNumber id="hot-time-limit" value={settings.limit} min={1} max={65535} precision={0} disabled={disabled}
        onChange={limit => { if (limit !== null) onChange({ ...settings, limit }); }} />
    </Field>
    <Checkbox checked={settings.attributeBuffs} disabled={disabled}
      onChange={event => onChange({ ...settings, attributeBuffs: event.target.checked })}>
      启用属性 Buff（测试客户端已加载热时 PVF）
    </Checkbox>
    <Checkbox checked={settings.nativeProgress ?? false} disabled={disabled}
      onChange={event => onChange({ ...settings, nativeProgress: event.target.checked })}>
      显示原生热时阶段（客户端和服务端使用相同期次 PVF）
    </Checkbox>
    {settings.stages.map((stage, index) => <fieldset key={index}>
      <legend>第 {index + 1} 阶</legend>
      <div className="fgrid">
        {fields.map(({ key, label, min, max }) => <Field key={key} label={label} htmlFor={`hot-time-${index}-${key}`}>
          <InputNumber id={`hot-time-${index}-${key}`} min={min} max={max} precision={0} disabled={disabled}
            value={stage[key]} onChange={number => {
              if (number !== null) onChange({ ...settings, stages: settings.stages.map((row, i) => i === index ? { ...row, [key]: number } : row) });
            }} />
        </Field>)}
      </div>
    </fieldset>)}
  </>;
}
