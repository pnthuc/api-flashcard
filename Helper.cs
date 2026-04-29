using AiFlashcard.Api.Models;

namespace AiFlashcard.Api;

public static class Helper
{
    public static void UpdateSRS(Flashcard card, int quality)
    {

        if (quality < 3)
        {
            card.Repetitions = 0;
            card.Interval = 1;
        }
        else
        {
            // Nếu nhớ
            if (card.Repetitions == 0)
                card.Interval = 1;
            else if (card.Repetitions == 1)
                card.Interval = 6;
            else
                card.Interval = (int)Math.Round(card.Interval * card.EaseFactor);

            card.Repetitions++;
        }

        card.EaseFactor = card.EaseFactor + (0.1f - (5 - quality) * (0.08f + (5 - quality) * 0.02f));
        
        if (card.EaseFactor < 1.3f) 
            card.EaseFactor = 1.3f;

        card.NextReview = DateTime.UtcNow.AddDays(card.Interval);
    }
}