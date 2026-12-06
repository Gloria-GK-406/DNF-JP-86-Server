import { InputNumber } from 'antd';
import { Field } from '../ui';
import type { ParameterEditorProps } from './eventModels';

const fields = [
  { key: 'monsterBoxPercent', label: '普通怪礼盒掉率 (%)', defaultValue: 15, min: 0, max: 100 },
  { key: 'eliteBoxPercent', label: '精英怪礼盒掉率 (%)', defaultValue: 35, min: 0, max: 100 },
  { key: 'bossBoxPercent', label: '首领礼盒掉率 (%)', defaultValue: 100, min: 0, max: 100 },
  { key: 'dailyBoxLimit', label: '账号每日开盒上限', defaultValue: 64, max: 256 },
  { key: 'clearsPerReset', label: '每次重置所需的通关次数', defaultValue: 30, max: 100 },
  { key: 'rewardItemId', label: '奖励堆叠道具 ID', defaultValue: 490002056, max: 2147483647 },
  { key: 'rewardCountPerColor', label: '每打完一色的奖励数量', defaultValue: 2, max: 100 },
] as const;

type Key = typeof fields[number]['key'];
type BalloonParameters = Record<Key, number>;

export function initialLuckyBalloon(parameters: unknown): BalloonParameters {
  const current = parameters as Partial<BalloonParameters> | null | undefined;
  return Object.fromEntries(fields.map(field => [field.key, current?.[field.key] ?? field.defaultValue])) as BalloonParameters;
}

export function LuckyBalloonParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const parameters = value as BalloonParameters;
  return <div className="fgrid">
    {fields.map(field => <Field key={field.key} label={field.label} htmlFor={`balloon-${field.key}`}>
      <InputNumber id={`balloon-${field.key}`} disabled={disabled} min={'min' in field ? field.min : 1} max={field.max} precision={0}
        value={parameters[field.key]} onChange={number => {
          if (number !== null) onChange({ ...parameters, [field.key]: number });
        }} />
    </Field>)}
  </div>;
}
