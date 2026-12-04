import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

export function initialGrowthEquipment(parameters: unknown) {
  const value = parameters as { pointsPerClear?: number } | null | undefined;
  return { pointsPerClear: value?.pointsPerClear ?? 5 };
}

export function GrowthEquipmentParameters({ value, onChange, disabled }: ParameterEditorProps) {
  return <label>
    推荐地下城每次通关点数
    <InputNumber size="small" min={1} max={200} precision={0} disabled={disabled}
      value={initialGrowthEquipment(value).pointsPerClear} onChange={pointsPerClear => {
        if (pointsPerClear !== null) onChange({ pointsPerClear });
      }} />
  </label>;
}
