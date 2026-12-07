import { Input } from 'antd';
import { Field } from '../ui';
import type { ParameterEditorProps } from './eventModels';

export function initialGrowthSupport(parameters: unknown) {
  return JSON.stringify(parameters ?? [], null, 2);
}

export function prepareGrowthSupport(value: unknown) {
  try {
    const rewards: unknown = JSON.parse(String(value));
    if (Array.isArray(rewards) && rewards.length > 0) return { value: rewards };
  } catch {
    // The server validates the individual reward entries after parsing.
  }
  return { error: '请输入含等级、物品编号和数量的奖励数组。' };
}

export function GrowthSupportParameters({ value, onChange, disabled }: ParameterEditorProps) {
  return <Field label="等级奖励（level、itemId、count）" htmlFor="growth-support-rewards">
    <Input.TextArea id="growth-support-rewards" rows={7} value={String(value)} disabled={disabled}
      onChange={event => onChange(event.target.value)} />
  </Field>;
}
