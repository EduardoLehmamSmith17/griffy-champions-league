using Griffy.Application.Catalog;
using Griffy.Domain.Catalog;
using Shouldly;

namespace Griffy.Api.Tests;

public sealed class ClubCsvTests
{
    [Fact]
    public void Template_parses_without_errors()
    {
        var result = ClubCsv.Parse(ClubCsv.Template);
        result.FileErrors.ShouldBeEmpty();
        var row = result.Rows.Single();
        row.Errors.ShouldBeEmpty();
        row.StarsTenths.ShouldBe(45);
        row.Type.ShouldBe(ClubType.Club);
    }

    [Fact]
    public void Accepts_comma_delimiter_quotes_and_decimal_point()
    {
        const string csv = "nome,cor_principal,estrelas,liga,tipo\n\"Clube, Teste\",#000000,5.0,\"Liga \"\"A\"\"\",selecao\r\n";
        var row = ClubCsv.Parse(csv).Rows.Single();
        row.Errors.ShouldBeEmpty();
        row.Name.ShouldBe("Clube, Teste");
        row.League.ShouldBe("Liga \"A\"");
        row.StarsTenths.ShouldBe(50);
        row.Type.ShouldBe(ClubType.NationalTeam);
    }

    [Fact]
    public void Reports_missing_and_unknown_columns()
    {
        var result = ClubCsv.Parse("nome;senha\nX;4\n");
        result.FileErrors.ShouldContain("Coluna obrigatória ausente: estrelas.");
        result.FileErrors.ShouldContain("Coluna desconhecida: senha.");
    }

    [Theory]
    [InlineData("4,3")]
    [InlineData("6")]
    [InlineData("0")]
    [InlineData("quatro")]
    public void Rejects_invalid_stars(string stars)
    {
        var row = ClubCsv.Parse($"nome;cor_principal;estrelas\nX;#000000;{stars}\n").Rows.Single();
        row.Errors.ShouldContain(e => e.StartsWith("Estrelas inválidas", StringComparison.Ordinal));
    }

    [Fact]
    public void Color_is_optional_and_derived_from_the_name()
    {
        var row = ClubCsv.Parse("nome;estrelas\nGrifo FC;5\n").Rows.Single();
        row.Errors.ShouldBeEmpty();
        row.PrimaryColor.ShouldBe(ClubCsv.MonogramColor("Grifo FC"));
        row.PrimaryColor.ShouldMatch("^#[0-9A-F]{6}$");
    }

    [Fact]
    public void Ignores_utf8_bom_and_blank_lines()
    {
        var row = ClubCsv.Parse("﻿nome;cor_principal;estrelas\n\nX;#000000;3,5\n\n").Rows.Single();
        row.Line.ShouldBe(3);
        row.StarsTenths.ShouldBe(35);
    }
}
