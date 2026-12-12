import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type BingoRules = { boxDropPercent: number };

export function initialBingoRules(parameters: unknown): BingoRules {
  const rules = parameters as Partial<BingoRules> | null | undefined;
  return { boxDropPercent: rules?.boxDropPercent ?? 5 };
}

export function BingoParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const rules = value as BingoRules;
  return <label>
    箱子掉落率 (%) <InputNumber aria-label="箱子掉落率" min={0} max={100} precision={0} disabled={disabled}
      value={rules.boxDropPercent} onChange={amount => {
        if (amount !== null) onChange({ boxDropPercent: amount });
      }} />
  </label>;
}
