import { expect, it } from 'vitest';
import { activityView, activityViews } from './activityViews';
import manifest from './managed-event-types.json';

it('页面登记键来自服务端声明，并为每个有专属参数的类型登记参数编辑器', () => {
  const declared = new Set(manifest.map(entry => entry.typeKey));
  expect(Object.keys(activityViews).filter(typeKey => !declared.has(typeKey))).toEqual([]);
  for (const { typeKey, hasParameters } of manifest) {
    expect(Boolean(activityView(typeKey)?.parameters?.Editor), typeKey).toBe(hasParameters);
  }
});
