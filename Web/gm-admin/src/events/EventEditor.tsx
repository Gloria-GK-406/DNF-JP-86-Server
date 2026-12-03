import { useRef, useState } from 'react';
import { App, Button, Drawer, Input } from 'antd';
import { useNotiBar } from '../NotiBar';
import { Field } from '../ui';
import { activityView } from './activityViews';
import type { EventConfiguration, EventEditAction, EventEntry } from './eventModels';

function inputTime(value: string | null) { return value ? new Date(new Date(value).getTime() + 8 * 3600000).toISOString().slice(0, 19) : ''; }

export function EventEditor({ entry, action, busy, uncertain, onClose, onReload, onSave }: {
  entry: EventEntry; action: EventEditAction; busy: boolean; uncertain: boolean;
  onClose: () => void; onReload: () => void; onSave: (configuration: EventConfiguration) => Promise<void>;
}) {
  const { modal } = App.useApp(); const noti = useNotiBar();
  const [form, setForm] = useState(() => ({ title: entry.title, shortName: entry.shortName, description: entry.description, startNotice: entry.startNotice,
    endNotice: entry.endNotice, startsAt: inputTime(entry.startsAt), endsAt: inputTime(entry.endsAt) }));
  const view = activityView(entry.type);
  const parameters = view?.parameters;
  const ParameterEditor = parameters?.Editor;
  const [parameterValue, setParameterValue] = useState(() => parameters?.initialValue(entry.parameters));
  const [dirty, setDirty] = useState(false); const [touched, setTouched] = useState(false); const confirming = useRef(false);
  const set = (patch: Partial<typeof form>) => { setForm(old => ({ ...old, ...patch })); setDirty(true); };
  function close() {
    if (busy || confirming.current) return;
    if (!dirty) onClose(); else modal.confirm({ title: '放弃尚未保存的修改？', okText: '放弃修改', cancelText: '继续编辑', onOk: onClose });
  }
  const nul = (value: string) => value.includes('\0');
  const errors = { title: !form.title.trim() || form.title.length > 80 ? '请输入 1—80 字的活动标题' : nul(form.title) ? '不能包含空字符' : '',
    shortName: !form.shortName.trim() || form.shortName.length > 40 ? '请输入 1—40 字的活动短名' : nul(form.shortName) ? '不能包含空字符' : '',
    startsAt: !form.startsAt ? '请配置开始时间' : '', endsAt: !form.endsAt ? '请配置结束时间' : '',
    text: [form.description, form.startNotice, form.endNotice].some(nul) ? '不能包含空字符' : '' };
  async function submit() {
    setTouched(true);
    if (busy || uncertain || confirming.current) return;
    if (Object.values(errors).some(Boolean)) { noti.error('请核对活动配置字段。'); return; }
    // Unchanged times keep the server's seconds and milliseconds so a progress-locked period is not altered by rounding.
    const startsAt = new Date(entry.startsAt && form.startsAt === inputTime(entry.startsAt) ? entry.startsAt : `${form.startsAt}+08:00`);
    const endsAt = new Date(entry.endsAt && form.endsAt === inputTime(entry.endsAt) ? entry.endsAt : `${form.endsAt}+08:00`);
    const valid = (date: Date) => Number.isFinite(date.getTime()) && date.getTime() >= 0 && date.getTime() / 1000 <= 4294967295;
    if (!valid(startsAt) || !valid(endsAt) || endsAt <= startsAt) { noti.error('请填写有效的起止时间，结束时间须晚于开始时间。'); return; }
    const configuration: EventConfiguration = { title: form.title.trim(), shortName: form.shortName.trim(), description: form.description.trim(),
      startNotice: form.startNotice.trim(), endNotice: form.endNotice.trim(), startsAt: startsAt.toISOString(), endsAt: endsAt.toISOString() };
    if (parameters) {
      const prepared = parameters.prepare?.(parameterValue) ?? { value: parameterValue };
      if ('error' in prepared) { noti.error(prepared.error); return; }
      configuration.parameters = prepared.value;
    }
    if (action === 'configure') { await onSave(configuration); return; }
    confirming.current = true;
    modal.confirm({ title: '确认新建活动期次？', content: '旧期次的进度、领取记录和已发邮件保留。新期次的玩家进度从头开始，创建后默认停用，需要另行启用。',
      okText: '确认新建期次', cancelText: '继续编辑', onOk: () => onSave(configuration), afterClose: () => { confirming.current = false; } });
  }
  const disabled = busy || uncertain;
  return <Drawer open size={620} onClose={close} mask={{ closable: false }} closable={!busy} keyboard={!busy} title={action === 'configure' ? '活动通用配置' : '新建活动期次'}
    footer={<div style={{ display: 'flex', gap: 8, justifyContent: 'flex-end' }}><Button disabled={busy} onClick={close}>取消</Button>
      {uncertain ? <Button type="primary" disabled={busy} onClick={onReload}>重新读取生效活动</Button>
        : <Button type="primary" loading={busy} onClick={() => void submit()}>{action === 'configure' ? '保存配置' : '新建期次'}</Button>}</div>}>
    <div className="form">
      <span className="faint small">{action === 'configure'
        ? view?.configureNotice ?? '保存配置保留本期进度；已有进度时不能修改有效期。活动启停请使用列表中的独立操作。'
        : '请核对新期次的展示信息和有效期；玩法规则沿用该活动的规则。'}</span>
      <div className="fgrid">
        <Field label="活动标题" htmlFor="event-title" err={touched ? errors.title || undefined : undefined} hint="1—80 字"><Input id="event-title" maxLength={80} disabled={disabled} value={form.title} onChange={x => set({ title: x.target.value })} /></Field>
        <Field label="活动短名" htmlFor="event-short" err={touched ? errors.shortName || undefined : undefined} hint="1—40 字"><Input id="event-short" maxLength={40} disabled={disabled} value={form.shortName} onChange={x => set({ shortName: x.target.value })} /></Field>
      </div>
      <Field label="活动说明" htmlFor="event-description" err={touched ? errors.text || undefined : undefined}><Input.TextArea id="event-description" rows={3} maxLength={1000} showCount disabled={disabled}
        placeholder="面向玩家的活动介绍（可留空）" value={form.description} onChange={x => set({ description: x.target.value })} /></Field>
      <div className="fgrid">
        <Field label="开始公告" htmlFor="event-start-notice"><Input.TextArea id="event-start-notice" rows={2} maxLength={200} disabled={disabled} placeholder="活动开始时展示的公告文案（可留空）"
          value={form.startNotice} onChange={x => set({ startNotice: x.target.value })} /></Field>
        <Field label="结束公告" htmlFor="event-end-notice"><Input.TextArea id="event-end-notice" rows={2} maxLength={200} disabled={disabled} placeholder="活动结束时展示的公告文案（可留空）"
          value={form.endNotice} onChange={x => set({ endNotice: x.target.value })} /></Field>
      </div>
      <div className="fgrid">
        <Field label="开始时间（北京时间 UTC+8）" htmlFor="event-starts" err={touched ? errors.startsAt || undefined : undefined}><Input id="event-starts" type="datetime-local" step="1" disabled={disabled}
          value={form.startsAt} onChange={x => set({ startsAt: x.target.value })} /></Field>
        <Field label="结束时间（北京时间 UTC+8）" htmlFor="event-ends" err={touched ? errors.endsAt || undefined : undefined}><Input id="event-ends" type="datetime-local" step="1" disabled={disabled}
          value={form.endsAt} onChange={x => set({ endsAt: x.target.value })} /></Field>
      </div>
      {ParameterEditor && <ParameterEditor value={parameterValue} disabled={disabled}
        onChange={value => { setParameterValue(value); setDirty(true); }} />}
    </div>
  </Drawer>;
}
