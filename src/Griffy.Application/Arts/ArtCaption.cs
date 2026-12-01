using System.Text;

namespace Griffy.Application.Arts;

/// <summary>
/// Share kit (PROMPT 10): deterministic pt-BR caption built from the same confirmed card the art draws. No AI and no
/// network: same card, same text. The admin edits it before sending to WhatsApp or posting on Instagram.
/// </summary>
public static class ArtCaption
{
    public static string Build(ArtKind kind, ArtCard card, string leagueName, string? siteUrl, string? instagram = null)
    {
        var b = new StringBuilder();
        b.Append(Intro(kind)).Append(' ').AppendLine(card.Title);
        if (!string.IsNullOrWhiteSpace(card.Subtitle))
        {
            b.AppendLine(card.Subtitle);
        }

        if (card.Home is { } home && card.Away is { } away && kind is ArtKind.PreMatch or ArtKind.Result or ArtKind.Rivalry)
        {
            b.AppendLine();
            var center = kind == ArtKind.PreMatch ? "x" : (card.Center ?? "x").Replace("|", " / ", StringComparison.Ordinal);
            b.Append(home.Name).Append(' ').Append(center).Append(' ').AppendLine(away.Name);
            if (kind != ArtKind.Rivalry && (home.Club is not null || away.Club is not null))
            {
                b.Append('(').Append(home.Club ?? "-").Append(" x ").Append(away.Club ?? "-").AppendLine(")");
            }
        }
        else if (kind == ArtKind.Champion && card.Home is { } champion)
        {
            b.AppendLine();
            b.Append("Parabéns, ").Append(champion.Name).AppendLine("!");
        }

        if (card.Rows.Count > 0)
        {
            b.AppendLine();
            foreach (var row in card.Rows)
            {
                var line = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(row.Label))
                {
                    // In round arts the label is the group letter.
                    line.Append(kind is ArtKind.RoundFixtures or ArtKind.RoundResults ? $"Grupo {row.Label} · " : $"{row.Label} ");
                }

                line.Append(row.Text);
                if (!string.IsNullOrWhiteSpace(row.Value))
                {
                    line.Append(" — ").Append(row.Value);
                }

                b.AppendLine(line.ToString());
            }
        }

        if (Call(kind) is { } call)
        {
            b.AppendLine().AppendLine(call);
        }

        b.AppendLine();
        b.AppendLine(card.Footer);
        if (siteUrl is not null)
        {
            b.Append("Tudo no site: ").AppendLine(siteUrl);
        }

        if (instagram is not null)
        {
            b.Append("Siga no Instagram: @").AppendLine(instagram);
        }

        b.Append('#').Append(Hashtag(leagueName));
        return b.ToString();
    }

    private static string Intro(ArtKind kind) => kind switch
    {
        ArtKind.PreMatch => "⚽ Jogo marcado:",
        ArtKind.Result => "📣 Resultado oficial:",
        ArtKind.Standings => "📊 Classificação atualizada:",
        ArtKind.TopScorers => "🥇 Corrida da artilharia:",
        ArtKind.Rivalry => "🔥 Rivalidade:",
        ArtKind.Champion => "🏆 Temos campeão:",
        ArtKind.Draw => "🎲 Sorteio confirmado:",
        ArtKind.Overview => "🏟️ Campeonato:",
        ArtKind.RoundFixtures => "🗓️ Próximos jogos:",
        ArtKind.RoundResults => "✅ Resultados:",
        ArtKind.BestDefence => "🧱 Defesas menos vazadas:",
        ArtKind.DeadlineAlert => "⏰ Prazo chegando:",
        _ => "📢",
    };

    private static string? Call(ArtKind kind) => kind switch
    {
        ArtKind.PreMatch or ArtKind.RoundFixtures => "Combinem o horário e mandem o resultado dentro do prazo.",
        ArtKind.DeadlineAlert => "Quem ainda não jogou: combinem já. Depois do prazo vale o que diz o regulamento.",
        ArtKind.Draw => "O sorteio é verificável: confira na página de transparência.",
        _ => null,
    };

    /// <summary>League name as a hashtag: letters and digits only (accents kept).</summary>
    public static string Hashtag(string leagueName)
    {
        var tag = new string([.. leagueName.Where(char.IsLetterOrDigit)]);
        return tag.Length == 0 ? "GriffyChampionsLeague" : tag;
    }
}
