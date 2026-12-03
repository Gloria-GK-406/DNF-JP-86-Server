import { useState } from 'react';
import { Button, InputNumber } from 'antd';
import { dropEntryGroups, dropEntryKeys, type DrawMultipliers } from './dropRateEntries';
import type { ParameterEditorProps } from './eventModels';

export function initialDropRates(parameters: unknown): DrawMultipliers {
  const rates = parameters as DrawMultipliers | null | undefined;
  return Object.fromEntries(dropEntryKeys.map(key => [key, rates?.[key] ?? 1]));
}

export function DropRateParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const multipliers = value as DrawMultipliers;
  const [allAt, setAllAt] = useState<number | null>(2);
  return <>
    <span className="faint small">倍率增加的是抽取次数（1—100 倍，1 倍为原样），不改变单次概率，也不保证产出严格增长。只影响地面掉落；进行中的副本从新建的房间开始生效；单次击杀超过 255 条的部分会被丢弃，100 倍未经实机验证。</span>
    <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
      <InputNumber aria-label="统一倍率" size="small" min={1} max={100} precision={0} disabled={disabled} value={allAt} onChange={setAllAt} />
      <Button size="small" disabled={disabled || allAt === null}
        onClick={() => onChange(Object.fromEntries(dropEntryKeys.map(key => [key, allAt])))}>全部设为此倍率</Button>
    </div>
    {dropEntryGroups.map(group => <div key={group.title}>
      <div className="strong small">{group.title}</div>
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12, marginTop: 4 }}>
        {group.entries.map(item => <label key={item.key} className="small" style={{ display: 'inline-flex', gap: 4, alignItems: 'center' }}>
          {item.label}
          <InputNumber aria-label={`${group.title}${item.label}倍率`} size="small" min={1} max={100} precision={0} disabled={disabled}
            value={multipliers[item.key]} onChange={rate => {
              if (rate !== null) onChange({ ...multipliers, [item.key]: rate });
            }} />
        </label>)}
      </div>
    </div>)}
  </>;
}
