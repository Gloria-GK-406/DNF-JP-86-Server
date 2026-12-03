import { InputNumber, Space } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type BingoRules = { dailyCubes: number; goldPerLine: number };

export function initialBingoRules(parameters: unknown): BingoRules {
  const rules = parameters as Partial<BingoRules> | null | undefined;
  return { dailyCubes: rules?.dailyCubes ?? 3, goldPerLine: rules?.goldPerLine ?? 1000 };
}

export function BingoParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const rules = value as BingoRules;
  return <Space wrap>
    <label>
      每日箱数 <InputNumber aria-label="宾果每日箱数" min={1} max={30} precision={0} disabled={disabled}
        value={rules.dailyCubes} onChange={amount => {
          if (amount !== null) onChange({ ...rules, dailyCubes: amount });
        }} />
    </label>
    <label>
      每档金币 <InputNumber aria-label="宾果每档金币" min={1} max={100000} precision={0} disabled={disabled}
        value={rules.goldPerLine} onChange={amount => {
          if (amount !== null) onChange({ ...rules, goldPerLine: amount });
        }} />
    </label>
  </Space>;
}
