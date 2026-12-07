import type { ParameterEditorProps } from './eventModels';

export function initialSnorkelingPhase(parameters: unknown) {
  if (typeof parameters === 'object' && parameters !== null && 'phase' in parameters) {
    const phase = parameters.phase;
    if (phase === 1 || phase === 2 || phase === 3) return { phase };
  }
  return { phase: 1 };
}

export function SnorkelingParameters({ value, onChange, disabled }: ParameterEditorProps) {
  const { phase } = initialSnorkelingPhase(value);
  return (
    <label>
      浮潜期次
      <select disabled={disabled} value={phase} onChange={event => onChange({ phase: Number(event.target.value) })}>
        <option value={1}>一期 · 红色珊瑚</option>
        <option value={2}>二期 · 白色珊瑚</option>
        <option value={3}>三期 · 黄色珊瑚</option>
      </select>
    </label>
  );
}
