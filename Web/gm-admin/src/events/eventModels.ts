export type EventEntry = { eventId: number; type: string; revision: number; seasonId: string; enabled: boolean;
  status: 'active' | 'disabled' | 'scheduled' | 'expired' | 'unavailable'; title: string; shortName: string;
  description: string; startNotice: string; endNotice: string; startsAt: string | null; endsAt: string | null;
  available: boolean; unavailableReason: string | null; updatedAt: string | null; updatedBy: string | null;
  supportsNewSeason: boolean; appliedActive?: boolean | null; appliedRevision?: number | null; appliedAt?: string | null;
  defaultNewSeasonDurationDays?: number;
  parameters?: unknown };

export type EventList = { entries: EventEntry[] };
export type EventEditAction = 'configure' | 'new-season' | 'enable';
export type EventAction = EventEditAction | 'disable';

export type EventSchedule = { startsAt: string; endsAt: string };
export type EventFields = Pick<EventEntry, 'title' | 'shortName' | 'description' | 'startNotice' | 'endNotice'> & EventSchedule;
export type EventConfiguration = EventFields & { parameters?: unknown };

export type ParameterEditorProps = {
  value: unknown;
  onChange: (value: unknown) => void;
  disabled: boolean;
};
