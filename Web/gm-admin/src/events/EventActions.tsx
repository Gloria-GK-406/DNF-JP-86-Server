import { Button, Dropdown, Popconfirm } from 'antd';
import { EllipsisOutlined } from '@ant-design/icons';
import { activityView } from './activityViews';
import type { EventEditAction, EventEntry } from './eventModels';

export function EventActions({ entry, locked, onEdit, onToggle }: {
  entry: EventEntry;
  locked: boolean;
  onEdit: (action: EventEditAction) => void;
  onToggle: (action: 'enable' | 'disable') => Promise<void>;
}) {
  const action = entry.enabled ? 'disable' : 'enable';
  const label = entry.enabled ? '停用' : '启用';
  const startNewSeason = !entry.enabled && entry.defaultNewSeasonDurationDays !== undefined;
  const disabled = locked || (!entry.enabled && (!entry.available || !entry.startsAt || !entry.endsAt));
  const defaultNotice = entry.enabled
    ? '停用后玩家不能继续参与活动或领取活动奖励；本期进度和已领取记录保留。'
    : '活动仅在配置的有效期内生效；本期进度和已领取记录保留，不会重复发奖。';

  return <>
    <Button size="small" type="text" disabled={locked} onClick={() => onEdit('configure')}>通用配置</Button>
    {startNewSeason
      ? <Button size="small" type="text" disabled={locked || !entry.available} onClick={() => onEdit('enable')}>{label}</Button>
      : <Popconfirm title={`${label}「${entry.title}」？`} description={activityView(entry.type)?.toggleNotice?.[action] ?? defaultNotice}
        okText={`确认${label}`} cancelText="取消" onConfirm={() => onToggle(action)} disabled={disabled}>
        <Button size="small" type="text" danger={entry.enabled} disabled={disabled}>{label}</Button>
      </Popconfirm>}
    {entry.supportsNewSeason && <Dropdown trigger={['click']} disabled={locked}
      menu={{ items: [{ key: 'new-season', label: '新建期次' }], onClick: () => onEdit('new-season') }}>
      <Button size="small" type="text" aria-label="更多" icon={<EllipsisOutlined />} />
    </Dropdown>}
  </>;
}
