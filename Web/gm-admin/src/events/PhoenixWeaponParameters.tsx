import { InputNumber } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type PhoenixWeaponSettings = { permanentClears: number };

export function initialPhoenixWeapon(parameters: unknown): PhoenixWeaponSettings {
  const settings = parameters as Partial<PhoenixWeaponSettings> | null;
  return { permanentClears: settings?.permanentClears ?? 99 };
}

export function PhoenixWeaponParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const { permanentClears } = value as PhoenixWeaponSettings;
  return <label className="small">
    <span>永久化所需通关次数</span>
    <InputNumber aria-label="永久化所需通关次数" disabled={disabled} value={permanentClears}
      min={3} max={99} precision={0} onChange={count => count !== null && onChange({ permanentClears: count })} />
  </label>;
}
