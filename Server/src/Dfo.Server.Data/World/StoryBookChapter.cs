namespace Dfo.Server.Data.World;

public sealed record StoryBookChapter(int QuestId, bool Completed, byte Job, byte[] CharacterName);
