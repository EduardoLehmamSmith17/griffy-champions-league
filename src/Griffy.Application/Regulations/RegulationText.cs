using System.Globalization;
using System.Text;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Regulations;

namespace Griffy.Application.Regulations;

/// <summary>
/// Regulation text (PRD §14, D5): the engine parameters are written from the season configuration, so the text
/// and the system never diverge; conduct rules decided by the organizer come in the default template.
/// </summary>
public static class RegulationText
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly Dictionary<TieBreaker, string> TieBreakers = new()
    {
        [TieBreaker.Points] = "pontos",
        [TieBreaker.GoalDifference] = "saldo de gols",
        [TieBreaker.GoalsFor] = "gols marcados",
        [TieBreaker.HeadToHead] = "confronto direto (mini-tabela entre os empatados)",
        [TieBreaker.Wins] = "número de vitórias",
        [TieBreaker.PlayoffMatch] = "partida de desempate",
    };

    private static string Format(CompetitionFormat f) => f switch
    {
        CompetitionFormat.League => "pontos corridos",
        CompetitionFormat.Groups => "fase de grupos",
        CompetitionFormat.Knockout => "mata-mata",
        _ => "fase de grupos seguida de mata-mata",
    };

    private static string Policy(PlatformPolicy p) => p switch
    {
        PlatformPolicy.SamePlatform => "somente entre a mesma plataforma (PS5 x PS5, Xbox x Xbox, PC x PC)",
        PlatformPolicy.CompatiblePlatforms => "entre plataformas compatíveis com crossplay",
        _ => "livre",
    };

    private static string Clubs(ClubAllocationMode m) => m switch
    {
        ClubAllocationMode.DrawFromStarPool => "sorteio verificável a partir dos clubes de 5 estrelas, descendo de meia em meia estrela até cobrir todos",
        ClubAllocationMode.Manual => "definidos pela organização (sempre identificados no site)",
        _ => "regra automática por estrelas",
    };

    /// <summary>Markdown block with every engine parameter of the season.</summary>
    public static string EngineBlock(Season season, string gameVersion)
    {
        var r = season.Rules;
        var b = new StringBuilder();
        b.AppendLine(CultureInfo.InvariantCulture, $"- Versão do jogo: **{gameVersion}**. Categoria: **{Category(season.Category)}**.{(season.Modality == Modality.RealClubs ? string.Empty : $" Modalidade: **{ModalityName(season.Modality)}**.")}");
        if (season.Modality == Modality.UltimateTeam)
        {
            b.AppendLine("- Cada jogador usa o próprio time do Ultimate Team; não há sorteio de clubes. O sorteio define grupos e confrontos.");
            foreach (var line in SquadLines(season.SquadRules))
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- {line}");
            }
        }

        if (season.Modality == Modality.Clubs)
        {
            b.AppendLine("- Cada time joga com o próprio elenco (capitão, vice e jogadores inscritos neste campeonato); não há sorteio de clubes.");
            foreach (var line in ClubsLines(season))
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- {line}");
            }
        }

        foreach (var line in ScheduleLines(season))
        {
            b.AppendLine(CultureInfo.InvariantCulture, $"- {line}");
        }

        foreach (var line in FinalLines(season))
        {
            b.AppendLine(CultureInfo.InvariantCulture, $"- {line}");
        }

        b.AppendLine(CultureInfo.InvariantCulture, $"- Pontuação: vitória **{r.PointsWin}**, empate **{r.PointsDraw}**, derrota **{r.PointsLoss}**.");
        b.AppendLine(CultureInfo.InvariantCulture, $"- Desempate, nesta ordem: {string.Join(", ", r.TieBreakers.Select(t => TieBreakers[t]))}.");
        b.AppendLine(CultureInfo.InvariantCulture, $"- WO: **{r.WalkoverWinnerGoals} x {r.WalkoverLoserGoals}** para quem compareceu; conta na tabela, nas estatísticas e na carreira.");
        b.AppendLine("- Gols da prorrogação contam; pênaltis decidem o confronto e nunca contam como gol (nas estatísticas, decisão por pênaltis é empate).");
        foreach (var d in season.Divisions.OrderBy(d => d.Order))
        {
            var c = d.Config;
            b.AppendLine();
            b.AppendLine(CultureInfo.InvariantCulture, $"**{d.Name}** — {Format(c.Format)}, peso do título {new string('★', d.TitleWeight)}:");
            b.AppendLine(CultureInfo.InvariantCulture, $"- Jogos {(c.HomeAndAway ? "em ida e volta" : "em turno único")}; 1ª fase {Policy(c.FirstStagePolicy)}.");
            if (c.HasGroups)
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- Grupos de cerca de {c.TargetGroupSize} jogadores{(c.Format == CompetitionFormat.GroupsThenKnockout ? $", {c.QualifiersPerGroup} classificados por grupo" : string.Empty)}.");
            }

            if (c.HasKnockout)
            {
                var crossing = c.HasGroups
                    ? "cruzamento 1º x 2º de outro grupo; BYE para as melhores campanhas"
                    : "sorteio verificável a cada fase até as quartas e, das quartas em diante, chave definida pelo sorteio; BYE sorteado quando sobram vagas";
                b.AppendLine(CultureInfo.InvariantCulture, $"- Mata-mata {(c.Knockout.TwoLeggedRounds ? "em ida e volta (o mais bem colocado decide em casa)" : "em jogo único")}{(c.Knockout.SingleLegFinal ? ", final em jogo único" : string.Empty)}{(c.Knockout.ThirdPlaceMatch ? ", com disputa de 3º lugar" : string.Empty)}; {crossing}; fases seguintes {Policy(c.KnockoutPolicy)}.");
            }

            if (season.Modality.UsesCatalogClubs())
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- Clubes: {Clubs(c.ClubAllocation)}{(c.MinimumStarsTenths > 0 ? $", mínimo de {(c.MinimumStarsTenths / 10m).ToString("0.#", PtBr)} estrelas" : string.Empty)}{(c.UniqueClubPerDivision ? "; um clube não se repete na divisão" : string.Empty)}. Cada jogador fica com o clube durante toda a competição.");
            }

            if (c.RoundDeadlineDays is { } days)
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- Prazo de {days} dias por rodada.");
            }

            if (season.Modality.UsesCatalogClubs() && c.ClubPool is { Count: > 0 } chosen)
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- Sorteio entre {chosen.Count} clubes escolhidos pela organização.");
            }

            if (c.EntryFeeCents is > 0 and var fee)
            {
                b.AppendLine(CultureInfo.InvariantCulture, $"- Inscrição de {Money(fee)} por jogador. Premiação: campeão {Domain.Competition.Engine.PrizeSplit.ChampionPercent}%, vice {Domain.Competition.Engine.PrizeSplit.RunnerUpPercent}% e administração {Domain.Competition.Engine.PrizeSplit.AdministrationPercent}% do total arrecadado.");
            }
        }

        return b.ToString().TrimEnd();
    }

    /// <summary>E4: how the final of an event is filled (slots, ties, declines, club conflicts).</summary>
    public static IReadOnlyList<string> FinalLines(Season season)
    {
        if (season.Role != CompetitionRole.Final || season.Qualification is not { } q)
        {
            return [];
        }

        var lines = new List<string>
        {
            $"Final do evento: classificam-se os **{q.PerCompetition}** primeiros de cada campeonato do evento{(q.BestOf > 0 ? $" e os **{q.BestOf}** melhores entre os demais" : string.Empty)}{(q.Invites.Count > 0 ? $", mais **{q.Invites.Count}** convidado(s)" : string.Empty)}.",
            "Ordem de cada campeonato: pódio confirmado, fase alcançada no mata-mata e depois a tabela ou a campanha.",
        };
        if (q.BestOf > 0)
        {
            lines.Add($"Melhores entre campeonatos com números diferentes de jogos, nesta ordem: {string.Join(", ", q.Criteria.Select(Criterion))}.");
        }

        lines.Add("Empate em todos os critérios: decidido em jogo classificatório registrado pela organização.");
        lines.Add("Quem desiste ou já joga outro campeonato da mesma modalidade passa a vaga ao próximo do mesmo campeonato; tudo fica público.");
        lines.Add("A vaga garantida já segura o finalista na modalidade até a final acabar.");
        if (season.Modality.UsesCatalogClubs())
        {
            lines.Add(q.ClubConflict switch
            {
                ClubConflictRule.Mirror => "Clubes: cada finalista leva o clube da sua competição; clube repetido é permitido (espelho).",
                ClubConflictRule.CampaignPriority => "Clubes: clube repetido fica com a melhor campanha; os demais recebem clube novo de mesmas estrelas em sorteio verificável.",
                ClubConflictRule.ConflictDraw => "Clubes: clube repetido vai a sorteio verificável; todos os envolvidos recebem clube novo de mesmas estrelas.",
                _ => "Clubes: novo sorteio geral para todos os finalistas.",
            });
        }

        return lines;
    }

    private static string Criterion(NormalizedCriterion c) => c switch
    {
        NormalizedCriterion.PointsRate => "aproveitamento de pontos",
        NormalizedCriterion.GoalDifferencePerMatch => "saldo de gols por jogo",
        NormalizedCriterion.GriffyRating => "Griffy Rating da categoria",
        _ => "gols marcados por jogo",
    };

    private static string ModalityName(Modality m) => m switch
    {
        Modality.UltimateTeam => "Ultimate Team",
        Modality.Clubs => "Clubs (Pro Clubs)",
        _ => "clubes reais",
    };

    /// <summary>D16 event type and schedule. Nothing is added for MVP 1 championships (multi-day, default schedule).</summary>
    public static IReadOnlyList<string> ScheduleLines(Season season)
    {
        if (season.EventType == EventType.MultiDay && season.ScheduleOverrides is null && season.Modality == Modality.RealClubs)
        {
            return [];
        }

        var s = season.Schedule;
        var lines = new List<string>
        {
            season.EventType == EventType.ShortTournament
                ? $"Tipo de evento: **tiro curto** (começa e termina no mesmo dia, uma partida a cada **{s.MatchMinutes} min**, contando do início de uma ao início da próxima)."
                : "Tipo de evento: **longo** (partidas em dias diferentes).",
            $"Toda partida com horário marcado tem tolerância de **{s.ToleranceMinutes} min** depois do horário. Depois disso ela fica como WO pendente e a organização confirma o WO para quem compareceu.",
        };
        if (season.Modality == Modality.Clubs)
        {
            lines.Add(season.EventType == EventType.ShortTournament
                ? "Jogadores podem ser inscritos no elenco até o início do evento."
                : $"Jogadores podem ser inscritos no elenco até **{s.RosterDeadlineHours} h** antes de cada jogo do time; quem entra depois só joga as partidas seguintes.");
            lines.Add("Cada capitão recebe um link pessoal para completar o time e inscrever jogadores; toda inscrição passa pela aprovação da organização antes de valer.");
        }

        if (s.CheckInMinutes > 0)
        {
            lines.Add($"Check-in: abre **{s.CheckInMinutes} min** antes do horário e fecha ao fim da tolerância. {(season.Modality == Modality.Clubs ? "O capitão" : "O participante")} faz o check-in pelo seu link; quem fez check-in é a referência da organização para confirmar um WO.");
        }

        if (s.CompetitorResults)
        {
            lines.Add($"Resultado: {(season.Modality == Modality.Clubs ? "cada capitão" : "cada participante")} envia o placar com o print da tela final pelo seu link. Placares iguais dos dois lados valem na hora; se divergirem, a organização decide pelas provas.");
        }

        return lines;
    }

    /// <summary>D14 squad parameters (only the limits the organizer set).</summary>
    public static IReadOnlyList<string> ClubsLines(Season season)
    {
        var c = season.ClubsRules ?? Griffy.Domain.Teams.ClubsRules.Default;
        var lines = new List<string>();
        if (c.MinOnField is { } field)
        {
            lines.Add($"Mínimo de **{field}** jogadores em campo.");
        }

        if (c.MinRoster is not null || c.MaxRoster is not null)
        {
            lines.Add(c switch
            {
                { MinRoster: { } min, MaxRoster: { } max } => $"Elenco de **{min} a {max}** jogadores.",
                { MinRoster: { } min } => $"Elenco com pelo menos **{min}** jogadores.",
                _ => $"Elenco com no máximo **{c.MaxRoster}** jogadores.",
            });
        }

        if (c.GoalkeeperRequired)
        {
            lines.Add("Goleiro obrigatório no elenco.");
        }

        if (c is { TransferWindowStart: { } start, TransferWindowEnd: { } end })
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"Janela de transferências: de {start:dd/MM/yyyy} a {end:dd/MM/yyyy}; fora dela o elenco não muda depois do congelamento."));
        }

        lines.Add("Um jogador só pode estar em um time por campeonato.");
        if (c.IndividualStats)
        {
            lines.Add("Estatísticas individuais ligadas: cada partida tem súmula com escalação, gols, assistências, gols contra e craque da partida, com print como evidência. Gols contra contam no placar, mas não para artilharia. Os rankings só usam súmulas que batem com o placar oficial.");
            lines.Add("Goleiro menos vazado: menor média de gols sofridos por jogo como goleiro titular, com pelo menos metade dos jogos do time; empate favorece quem jogou mais.");
        }

        return lines;
    }

    /// <summary>D13 squad restrictions, checked by evidence (squad screenshot).</summary>
    public static IReadOnlyList<string> SquadLines(SquadRules? rules)
    {
        if (rules is null || rules.IsEmpty)
        {
            return ["Elenco livre: sem restrições de overall, raridade, liga ou nacionalidade."];
        }

        var lines = new List<string>();
        if (rules.MaxSquadOverall is { } max)
        {
            lines.Add($"Overall máximo do elenco: **{max}**.");
        }

        if (rules.MaxPlayersAboveOverall is { } count && rules.AboveOverall is { } above)
        {
            lines.Add($"No máximo **{count}** jogador(es) com overall acima de **{above}**.");
        }

        if (rules.Rarity is { } rarity)
        {
            lines.Add($"Raridade: {rarity}.");
        }

        if (rules.League is { } league)
        {
            lines.Add($"Liga: {league}.");
        }

        if (rules.Nationality is { } nationality)
        {
            lines.Add($"Nacionalidade: {nationality}.");
        }

        if (rules.FreeText is { } text)
        {
            lines.Add(text);
        }

        lines.Add("As restrições são conferidas pelo print do elenco, que a organização pode pedir em qualquer partida.");
        return lines;
    }

    private static string Money(int cents) => (cents / 100m).ToString("C", PtBr);

    private static string Category(CompetitionCategory c) => c switch
    {
        CompetitionCategory.Cup => "copa",
        CompetitionCategory.Friendly => "amistoso (não dá título)",
        _ => "principal",
    };

    /// <summary>Replaces the engine placeholder with the current parameters.</summary>
    public static string Render(string markdown, Season season, string gameVersion) =>
        markdown.Replace(RegulationVersion.EnginePlaceholder, EngineBlock(season, gameVersion), StringComparison.Ordinal);

    /// <summary>Default template (PRD §14 + rules decided on 30/11/2026), editable by the organizer.</summary>
    public static string DefaultTemplate(Season season) => $"""
        # Regulamento — {season.Name} · {season.Edition}

        ## 1. Formato e regras do sistema

        {RegulationVersion.EnginePlaceholder}

        ## 2. Partidas

        - Todas as partidas são em ida e volta, conforme o calendário. Cada tempo deve ser configurado com **4 minutos** (8 minutos de jogo).
        - O mandante cria a partida e envia a foto do placar final no grupo, marcando o visitante.
        - A gravação da partida é obrigatória (pode ser pedida em contestação). Transmissão ao vivo é opcional.
        - **Queda de conexão**: o jogo volta da minutagem em que parou e joga-se o restante da partida. Na **4ª queda** do mesmo jogador, o jogo é encerrado com **1 x 0** para quem não caiu.

        ## 3. Jogo limpo

        O objetivo é um campeonato transparente e competitivo. Toda punição é publicada no site com o motivo.

        - **Combinar resultado é proibido.** Resultado combinado comprovado: **derrota dupla por 0 x 3** para os dois jogadores e **perda de 3 pontos** na tabela para cada um. Se forem pegos de novo, os jogadores podem ser **excluídos do campeonato**, e os jogos restantes deles viram WO para os adversários.
        - No mata-mata, resultado combinado elimina os dois jogadores: a vaga vai para uma repescagem entre os 2 melhores perdedores daquela fase.
        - **Segurar o resultado** (anti-jogo, ficar com a bola só para o tempo passar) é punido: com as provas levantadas, o infrator **perde a partida por 1 x 0**.
        - Conduta e respeito entre os jogadores: *regra a definir pela organização antes do início.*

        ## 4. Sorteio e transparência

        - Grupos, confrontos e clubes são sorteados ao vivo pelo sistema, com prova de verificação publicada antes e depois.
        - Depois de confirmado, o sorteio só pode ser refeito pela organização, antes de qualquer resultado e com motivo público.
        - Correções de resultado, WO, punições e anulações ficam no histórico público.

        ## 5. Disposições finais

        - Casos não previstos são decididos pela organização, sempre com registro público do motivo.
        """;
}
