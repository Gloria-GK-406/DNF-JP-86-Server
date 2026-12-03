export type EventEntry = { eventId: number; type: string; revision: number; seasonId: string; enabled: boolean;
  status: 'active' | 'disabled' | 'scheduled' | 'expired' | 'unavailable'; title: string; shortName: string;
  description: string; startNotice: string; endNotice: string; startsAt: string | null; endsAt: string | null;
  available: boolean; unavailableReason: string | null; updatedAt: string | null; updatedBy: string | null;
  supportsNewSeason: boolean; appliedActive?: boolean | null; appliedRevision?: number | null; appliedAt?: string | null;
  parameters?: unknown };

export type EventList = { entries: EventEntry[] };
export type EventEditAction = 'configure' | 'new-season';
export type EventAction = EventEditAction | 'enable' | 'disable';

export type EventFields = Pick<EventEntry, 'title' | 'shortName' | 'description' | 'startNotice' | 'endNotice'> & {
  startsAt: string; endsAt: string;
};
export type EventConfiguration = EventFields & { parameters?: unknown };

export type ParameterEditorProps = {
  value: unknown;
  onChange: (value: unknown) => void;
  disabled: boolean;
};
