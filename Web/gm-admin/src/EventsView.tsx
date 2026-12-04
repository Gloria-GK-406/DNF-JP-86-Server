import { useEffect, useRef, useState } from 'react';
import { Button, Table, Typography } from 'antd';
import { ReloadOutlined } from '@ant-design/icons';
import { api, ApiError } from './api';
import { activityView } from './events/activityViews';
import { EventActions } from './events/EventActions';
import { EventEditor } from './events/EventEditor';
import type { EventAction, EventConfiguration, EventEditAction, EventEntry, EventList, EventSchedule } from './events/eventModels';
import { bjTime } from './format';
import { useNotiBar } from './NotiBar';
import { LockBanner, MoreToggle, PageHead, Panel, Pill, useExpanded, type PillKind } from './ui';
import { useGmRead } from './useGmRead';

type Access = { onExpired: () => void; onDenied: () => void };
const statuses: Record<EventEntry['status'], [string, PillKind]> = { active: ['生效中', 'ok'], disabled: ['已停用', 'attn'], scheduled: ['未开始', 'idle'], expired: ['已结束', 'idle'], unavailable: ['规则不可用', 'crit'] };
const successes = { configure: '活动配置已保存，当前期次进度保留。', enable: '活动已启用，按配置时间生效。',
  disable: '活动已停用，当前期次进度保留。', 'new-season': '新期次已建立，当前处于停用状态；启用后玩家从头开始。' };

/** Schedule lanes over a fixed window around today (Beijing time), 50 days wide. */
export function EventTimeline({ events, limit, expandKey = 'timeline' }: { events: EventEntry[]; limit?: number; expandKey?: string }) {
  const [expanded, toggle] = useExpanded(expandKey);
  const day = 86400000; const today = Date.now();
  const from = today - 25 * day; const to = today + 25 * day;
  const pos = (t: number) => Math.min(100, Math.max(0, (t - from) / (to - from) * 100));
  // Ticks sit at ±10 and ±20 days so the 今天 marker at the centre never collides with one.
  const ticks = [-20, -10, 10, 20].map(offset => today + offset * day);
  const order = { active: 0, scheduled: 1, disabled: 2, unavailable: 3, expired: 4 };
  const all = events.filter(e => e.startsAt && e.endsAt).sort((a, b) => order[a.status] - order[b.status] || a.startsAt!.localeCompare(b.startsAt!));
  const rows = limit && !expanded ? all.slice(0, limit) : all;
  if (all.length === 0) return <div className="empty-line">还没有配置了有效期的活动</div>;
  return <><div className="timeline" aria-label="活动排期">
    <div className="tl-row"><span className="faint" style={{ fontSize: 11.5 }}>北京时间</span><div className="tl-scale">{ticks.map(t => <span key={t} style={{ left: `${pos(t)}%` }}>{bjTime(t).slice(5, 10)}</span>)}
      <span style={{ left: `${pos(today)}%`, color: 'var(--crit)' }}>今天</span></div></div>
    {rows.map(e => { const start = new Date(e.startsAt!).getTime(); const end = new Date(e.endsAt!).getTime();
      const kind = e.status === 'active' ? 'active' : e.status === 'scheduled' ? 'scheduled' : 'expired';
      return <div className="tl-row" key={e.eventId}><span className="name" title={`${e.title} · ${bjTime(e.startsAt)} → ${bjTime(e.endsAt)}`}>{e.title} <span className="faint">{e.shortName}</span></span>
        <div className="tl-lane"><div className="tl-today" style={{ left: `${pos(today)}%` }} />
          {end >= from && start <= to && <div className={`tl-bar ${kind}`} style={{ left: `${pos(start)}%`, width: `${Math.max(1, pos(end) - pos(start))}%` }} />}</div></div>; })}
    <div className="legend"><span><i style={{ background: 'var(--accent)' }} />生效中</span><span><i style={{ border: '1.5px dashed var(--accent)' }} />未开始</span>
      <span><i style={{ background: 'var(--ink-3)', opacity: .4 }} />已结束 / 停用</span></div>
  </div>{limit ? <MoreToggle hidden={all.length - limit} expanded={expanded} onToggle={toggle} summary={`其余 ${all.length - limit} 个活动`} /> : null}</>;
}

export function EventsView(access: Access) {
  const current = useGmRead<EventList>('events', access.onExpired, access.onDenied);
  const noti = useNotiBar();
  const [editor, setEditor] = useState<{ entry: EventEntry; action: EventEditAction }>();
  const [settings, setSettings] = useState<Pick<EventEntry, 'type' | 'title'>>();
  const [busy, setBusy] = useState(false); const [uncertain, setUncertain] = useState(false);
  const saving = useRef(false); const blocked = useRef(false); const reloading = useRef(false); const alive = useRef(true);
  useEffect(() => { alive.current = true; return () => { alive.current = false; }; }, []);
  useEffect(() => {
    if (reloading.current && current.data && !current.busy) { reloading.current = false; blocked.current = false; setUncertain(false); }
  }, [current.data, current.busy]);
  async function change(entry: EventEntry, action: EventAction, configuration?: EventConfiguration | EventSchedule) {
    if (!alive.current || saving.current || blocked.current) return;
    saving.current = true; setBusy(true);
    try {
      await api<EventList>('events', { eventId: entry.eventId, expectedRevision: entry.revision, action, ...configuration });
      if (alive.current) { setEditor(undefined); current.refresh(); noti.success(successes[action]); }
    } catch (failure) {
      if (!alive.current) return;
      if (failure instanceof ApiError && failure.status === 401) access.onExpired();
      else if (failure instanceof ApiError && failure.status === 403) access.onDenied();
      else {
        if (!(failure instanceof ApiError) || failure.status >= 500 || failure.status === 409 || failure.outcome === 'unknown') { blocked.current = true; setUncertain(true); }
        noti.failure(failure);
      }
    } finally { saving.current = false; if (alive.current) setBusy(false); }
  }
  function reload() {
    if (saving.current || current.busy) return;
    setEditor(undefined); setSettings(undefined); reloading.current = true; current.refresh();
  }
  const locked = busy || uncertain || current.busy || !current.data;
  const Settings = settings && activityView(settings.type)?.Settings;
  const entries = current.data?.entries ?? [];
  return <div className="page">
    <PageHead title="活动管理" info="时间均为北京时间（UTC+8）。活动的启用确认会说明是否开始新期次。各活动的玩法规则在“设置”里查看。">
      <Button size="small" icon={<ReloadOutlined />} loading={current.busy} disabled={busy} onClick={reload}>{uncertain ? '重新读取生效活动' : '刷新活动'}</Button>
    </PageHead>
    {uncertain && <LockBanner onReload={reload} busy={current.busy} what="活动" label="重新读取生效活动" />}
    <Panel title="排期">{current.data ? <EventTimeline events={entries} /> : <div className="empty-line">{current.busy ? '正在读取…' : '暂未读取到活动'}</div>}</Panel>
    <Panel title="已注册活动" count={entries.length} flush>
      <Table<EventEntry> className="ledger" size="small" rowKey="eventId" dataSource={entries} loading={current.busy} pagination={false} scroll={{ x: 980 }}
        locale={{ emptyText: current.error ? '读取失败' : '没有已注册的活动' }} columns={[
          { title: '活动', key: 't', render: (_, e) => <span><span className="strong">{e.title}</span> <span className="faint small">{e.shortName}</span> <span className="id">#{e.eventId}</span></span> },
          { title: '类型 · 期次', key: 'k', render: (_, e) => <span>{activityView(e.type)?.label ?? e.type} · <Typography.Text copyable={{ text: e.seasonId }} className="mono small">{e.seasonId.length > 14 ? `${e.seasonId.slice(0, 14)}…` : e.seasonId}</Typography.Text>
            <span className="faint small"> v{e.revision}</span></span> },
          { title: '状态', key: 's', width: 120, render: (_, e) => <span><Pill kind={statuses[e.status][1]}>{statuses[e.status][0]}</Pill>
            {activityView(e.type)?.statusDetails?.(e).map(detail => <div key={detail} className="faint small">{detail}</div>)}
            {!e.available && <div className="faint small">{e.unavailableReason ?? '活动规则暂不可用'}</div>}</span> },
          { title: '有效期（北京时间）', key: 'p', render: (_, e) => e.startsAt ? <span className="mono small">{bjTime(e.startsAt)} → {bjTime(e.endsAt)}</span> : <span className="faint small">{e.defaultNewSeasonDurationDays === undefined ? '配置有效期后才能启用' : '启用时设定有效期'}</span> },
          { title: '', key: 'op', align: 'end', width: 270, fixed: 'right', render: (_, e) => <span style={{ display: 'inline-flex', gap: 2, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
            {activityView(e.type)?.Settings && <Button size="small" onClick={() => setSettings({ type: e.type, title: e.title })}>设置活动</Button>}
            <EventActions entry={e} locked={locked} onEdit={action => setEditor({ entry: structuredClone(e), action })}
              onToggle={action => change(e, action)} />
          </span> },
        ]} />
    </Panel>
    {editor && <EventEditor key={`${editor.action}:${editor.entry.eventId}:${editor.entry.revision}`} {...editor} busy={busy} uncertain={uncertain}
      onClose={() => setEditor(undefined)} onReload={reload} onSave={configuration => change(editor.entry, editor.action, configuration)} />}
    {settings && Settings && <Settings title={settings.title} onClose={() => setSettings(undefined)} {...access} />}
  </div>;
}
