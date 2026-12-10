import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type FatigueReward = { requiredFatigue: number; itemId: number; count: number };

export function initialFatigueReward(parameters: unknown): FatigueReward {
  const values = parameters as Partial<FatigueReward> | null | undefined;
  return {
    requiredFatigue: values?.requiredFatigue ?? 80,
    itemId: values?.itemId ?? 10089840,
    count: values?.count ?? 1,
  };
}

const fields = [
  { key: 'requiredFatigue', label: '累计疲劳门槛', max: 10000 },
  { key: 'itemId', label: '奖励物品编号', max: 2147483647 },
  { key: 'count', label: '奖励数量', max: 1000 },
] as const;

export function FatigueRewardParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const values = initialFatigueReward(value);
  return <div>
    {fields.map(({ key, label, max }) => <label key={key} className="small">
      {label}
      <InputNumber aria-label={label} size="small" min={1} max={max} precision={0}
        disabled={disabled} value={values[key]} onChange={number => {
          if (number !== null) onChange({ ...values, [key]: number });
        }} />
    </label>)}
    <p className="faint small">城镇聊天输入 !fatigue claim 领取。80 点、物品 10089840、数量 1 时也支持客户端原生请求。</p>
  </div>;
}
