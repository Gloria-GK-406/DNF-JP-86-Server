import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type DiceBoardRewards = { tileGold: number; lapGold: number };

const fields = [
  { key: 'tileGold', label: '金币格奖励' },
  { key: 'lapGold', label: '过圈奖励' },
] as const;

export function DiceBoardParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const rewards = value as DiceBoardRewards;
  return <>
    <span className="faint small">奖励以金币邮件发放。填写 0 可停发对应奖励。</span>
    {fields.map(({ key, label }) => <label key={key} className="small">
      {label}
      <InputNumber aria-label={label} size="small" min={0} max={100000} precision={0}
        value={rewards[key]} disabled={disabled}
        onChange={gold => { if (gold !== null) onChange({ ...rewards, [key]: gold }); }} />
    </label>)}
  </>;
}
