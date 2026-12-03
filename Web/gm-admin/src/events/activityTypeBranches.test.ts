/// <reference types="vite/client" />
import { parseSync, Visitor, type ESTree } from 'vite';
import { expect, it } from 'vitest';
import manifest from './managed-event-types.json';

const typeKeys = new Set(manifest.map(entry => entry.typeKey));
const equalityOperators = new Set(['===', '!==', '==', '!=']);
const membershipMethods = new Set(['includes', 'indexOf', 'lastIndexOf']);

function isActivityKey(node: ESTree.Node | null) {
  if (node?.type === 'Literal') return typeof node.value === 'string' && typeKeys.has(node.value);
  if (node?.type === 'TemplateLiteral' && node.expressions.length === 0) {
    return typeKeys.has(node.quasis[0].value.cooked ?? '');
  }
  return false;
}

function typeKeyBranches(file: string, source: string): string[] {
  const parsed = parseSync(file, source);
  expect(parsed.errors, file).toEqual([]);

  const violations: string[] = [];
  const report = (node: ESTree.Node) => {
    const line = source.slice(0, node.start).split('\n').length;
    violations.push(`${file}:${line} ${source.slice(node.start, node.end)}`);
  };
  new Visitor({
    BinaryExpression(node) {
      if (equalityOperators.has(node.operator) && (isActivityKey(node.left) || isActivityKey(node.right))) report(node);
    },
    SwitchCase(node) {
      if (node.test && isActivityKey(node.test)) report(node.test);
    },
    CallExpression(node) {
      const callee = node.callee;
      if (callee.type !== 'MemberExpression' || callee.property.type !== 'Identifier') return;
      if (membershipMethods.has(callee.property.name) && callee.object.type === 'ArrayExpression'
        && callee.object.elements.some(isActivityKey)) report(node);
      if (callee.property.name === 'is' && callee.object.type === 'Identifier' && callee.object.name === 'Object'
        && node.arguments.some(isActivityKey)) report(node);
    },
  }).visit(parsed.program);
  return violations;
}

it('生产前端只在页面登记表按具体活动类型键分派', () => {
  const sources = import.meta.glob<string>([
    '/src/**/*.{ts,tsx,js,jsx}',
    '!/src/**/*.{test,spec}.{ts,tsx,js,jsx}', '!/src/events/activityViews.ts',
  ], { eager: true, query: '?raw', import: 'default' });
  expect(sources['/src/EventsView.tsx']).toBeDefined();
  expect(sources['/src/events/activityViews.ts']).toBeUndefined();
  expect(Object.entries(sources).flatMap(([file, source]) => typeKeyBranches(file, source))).toEqual([]);
});

it('源码守护识别等值、不等、switch 和成员判断，允许动态查表及专属接口路径', () => {
  const source = [
    "const enabled = entry.type === 'drop-rate';",
    "const hidden = 'lucky-character' !== entry?.['type'];",
    'switch (type) { case `weekly-attendance`: show(); break; }',
    "if (['joust', 'guardian-altar-entrance'].includes(type)) show();",
    "if (Object.is(type, 'joust')) show();",
    "const path = 'events/joust/settings';",
    "const view = activityView(entry.type);",
    "// if (type === 'joust') show();",
  ].join('\n');
  expect(typeKeyBranches('fixture.tsx', source)).toEqual([
    "fixture.tsx:1 entry.type === 'drop-rate'",
    "fixture.tsx:2 'lucky-character' !== entry?.['type']",
    'fixture.tsx:3 `weekly-attendance`',
    "fixture.tsx:4 ['joust', 'guardian-altar-entrance'].includes(type)",
    "fixture.tsx:5 Object.is(type, 'joust')",
  ]);
});
