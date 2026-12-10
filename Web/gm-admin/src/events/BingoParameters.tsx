import { InputNumber, Space } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type BingoRules = { dailyCubes: number; goldPerLine: number; boxDropPercent: number };

export function initialBingoRules(parameters: unknown): BingoRules {
  const rules = parameters as Partial<BingoRules> | null | undefined;
  return { dailyCubes: rules?.dailyCubes ?? 3, goldPerLine: rules?.goldPerLine ?? 1000, boxDropPercent: rules?.boxDropPercent ?? 5 };
}

export function BingoParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const rules = value as BingoRules;
  return <Space wrap>
    <label>
      文字版每日箱数 <InputNumber aria-label="文字版每日箱数" min={1} max={30} precision={0} disabled={disabled}
        value={rules.dailyCubes} onChange={amount => {
          if (amount !== null) onChange({ ...rules, dailyCubes: amount });
        }} />
    </label>
    <label>
      原生箱掉落率 (%) <InputNumber aria-label="原生箱掉落率" min={0} max={100} precision={0} disabled={disabled}
        value={rules.boxDropPercent} onChange={amount => {
          if (amount !== null) onChange({ ...rules, boxDropPercent: amount });
        }} />
    </label>
    <label>
      文字版每档金币 <InputNumber aria-label="数字揭秘赢好礼文字版每档金币" min={1} max={100000} precision={0} disabled={disabled}
        value={rules.goldPerLine} onChange={amount => {
          if (amount !== null) onChange({ ...rules, goldPerLine: amount });
        }} />
    </label>
  </Space>;
}
