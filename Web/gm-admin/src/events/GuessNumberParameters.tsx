import { Checkbox, InputNumber, Select } from 'antd';
import { Field } from '../ui';
import type { ParameterEditorProps } from './eventModels';

type GuessNumberSettings = { dailyRounds: number; boxDropPercent: number; rewardsEnabled: boolean };

export function initialGuessNumber(parameters: unknown): GuessNumberSettings {
  const settings = parameters as Partial<GuessNumberSettings> | null | undefined;
  return {
    dailyRounds: settings?.dailyRounds ?? 3,
    boxDropPercent: settings?.boxDropPercent ?? 5,
    rewardsEnabled: settings?.rewardsEnabled ?? true,
  };
}

const options = [1, 2, 3, 4, 5].map(value => ({ value, label: String(value) }));

export function GuessNumberParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const settings = initialGuessNumber(value);
  return <>
    <Field label="每日最多命中轮数" htmlFor="guess-number-rounds">
      <Select id="guess-number-rounds" disabled={disabled} options={options.slice(0, 3)}
        value={settings.dailyRounds} onChange={dailyRounds => onChange({ ...settings, dailyRounds })} />
    </Field>
    <Field label="适正地下城怪物掉落数字盒 (%)" htmlFor="guess-number-drop-rate">
      <InputNumber id="guess-number-drop-rate" disabled={disabled} min={0} max={100} precision={0}
        value={settings.boxDropPercent}
        onChange={boxDropPercent => { if (boxDropPercent !== null) onChange({ ...settings, boxDropPercent }); }} />
    </Field>
    <Checkbox disabled={disabled} checked={settings.rewardsEnabled}
      onChange={event => onChange({ ...settings, rewardsEnabled: event.target.checked })}>发放猜数奖励</Checkbox>
  </>;
}
