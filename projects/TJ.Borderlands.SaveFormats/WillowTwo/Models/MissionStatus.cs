// TJ's SaveFormats: typed WillowTwo save model. The property
// surface mirrors the save schema the games write; serialization
// runs through TjProtoSerializer.
namespace TJ.Borderlands.SaveFormats.WillowTwo.Models
{
    public enum MissionStatus : byte
    {
        NotStarted = 0,
        Active = 1,
        RequiredObjectivesComplete = 2,
        ReadyToTurnIn = 3,
        Complete = 4,
        Failed = 5,
    }
}
