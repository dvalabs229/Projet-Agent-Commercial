namespace Agent24.ViewModels;

// Page à deux panneaux : la liste, et la conversation ouverte (null tant qu'aucune n'est choisie).
public class ConversationsPageViewModel
{
    public List<ConversationResumeViewModel> Conversations { get; set; } = new();
    public DetailConversationViewModel? Ouverte { get; set; }
}
