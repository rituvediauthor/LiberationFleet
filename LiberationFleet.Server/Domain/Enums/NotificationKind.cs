namespace LiberationFleet.Server.Domain.Enums;

public enum NotificationKind
{
    NewProposal = 1,
    ProposalRejected = 2,
    ProposalAccepted = 3,
    NewGifts = 4,
    NewCycle = 5,
    NewSeason = 6,
    NewChatMessage = 7,
    NewReply = 8,
    NewForumPost = 9,
    // 10 reserved (removed kind)
    NewForumComment = 11,
    // 12 reserved (removed kind)
    NewCrewmate = 13,
    JoinRequestFromPerson = 14,
    JoinRequestFromCrew = 15,
    NewRule = 16,
    RuleDeleted = 17,
    RuleEdited = 18,
    CrewSettingChanged = 19,
    CrewmateKicked = 20,
    Mention = 21,
    CrewmateRejoinAllowed = 22,
    NewLibraryRequest = 23,
    LibraryRequestDenied = 24,
    LibraryRequestCompleted = 25,
    NewLibraryRequestMessage = 26,
    LibraryUnitBrokenReported = 27,
    LibraryUnitBrokenConfirmed = 28,
    LibraryUnitReportedFixed = 29,
    SurvivalThresholdsRefreshed = 30,
    NewFleetGifts = 31,
    NewFleetProposal = 32,
    FleetSettingChanged = 33,
    NewFleetChatMessage = 34,
    NewFleetForumPost = 35,
    NewFleetForumComment = 36,
    NewEmergencyRequest = 37,
    ForumPostLiked = 38,
    ForumCommentLiked = 39,
    NewFleetRule = 40,
    FleetRuleDeleted = 41,
    FleetRuleEdited = 42,
    FleetProposalAccepted = 43,
    FleetProposalRejected = 44,
    NewFleetReply = 45,
    FleetMention = 46,
    FleetForumPostLiked = 47,
    FleetForumCommentLiked = 48,
    NewGiftComment = 49,
    GiftEntryLiked = 50,
    GiftCommentLiked = 51,
    NewGiftReply = 52,
    NewProposalReply = 53,
    NewFleetProposalReply = 54,
    FriendRequest = 55,
    FriendRequestAccepted = 56,
    NewDirectMessage = 57,
    ChatMessageLiked = 58,
    LibraryTaskScheduleChanged = 59,
    /// <summary>
    /// Join request approved while already in a crew — applicant must Switch or Stay.
    /// </summary>
    CrewJoinSwitchOffer = 60,
    /// <summary>Crew gift recorded where the viewer is the recipient.</summary>
    GiftReceivedByMe = 61,
    /// <summary>Crew gift recorded where the viewer is the intermediary.</summary>
    IntermediaryGift = 62,
    /// <summary>Fleet gift recorded where the viewer is the recipient.</summary>
    FleetGiftReceivedByMe = 63,
    /// <summary>Fleet gift recorded where the viewer is the intermediary.</summary>
    FleetIntermediaryGift = 64,
    /// <summary>Someone submitted a quest completion awaiting the creator's confirm/deny.</summary>
    LibraryTaskCompletionSubmitted = 65,
    /// <summary>A crew space event the viewer set a reminder for is coming up.</summary>
    ForumEventReminder = 66,
    /// <summary>A fleet space event the viewer set a reminder for is coming up.</summary>
    FleetForumEventReminder = 67
}
