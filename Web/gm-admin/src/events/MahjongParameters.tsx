import { Checkbox } from 'antd';
import type { ParameterEditorProps } from './eventModels';

type MahjongSettings = { promptWindow: boolean; awardTickets: boolean };

export function initialMahjong(parameters: unknown): MahjongSettings {
  return (parameters as MahjongSettings | null | undefined) ?? { promptWindow: false, awardTickets: true };
}

export function MahjongParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const settings = initialMahjong(value);
  return <>
    <Checkbox checked={settings.promptWindow} disabled={disabled}
      onChange={event => onChange({ ...settings, promptWindow: event.target.checked })}>
      进城时唤起窗口，回城仅剩一次时提示
    </Checkbox>
    <Checkbox checked={settings.awardTickets} disabled={disabled}
      onChange={event => onChange({ ...settings, awardTickets: event.target.checked })}>
      通过回合时邮寄麻将凭证
    </Checkbox>
  </>;
}
