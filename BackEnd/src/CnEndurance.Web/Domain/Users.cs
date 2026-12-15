using Microsoft.AspNetCore.Identity;

namespace CnEndurance.Web.Domain;

/// <summary>Usuário do Identity (§4.1). Papéis: <see cref="Roles"/>.</summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();

    public string Nome { get; set; } = "";
    public string? Telefone { get; set; }
    public string? FotoPerfilKey { get; set; }
    public DateOnly? DataNascimento { get; set; }
    public UnidadeDistancia UnidadeDistancia { get; set; } = UnidadeDistancia.Km;
    public Tema Tema { get; set; } = Tema.Escuro; // §11.3: escuro é o padrão
    public DateTime? ConsentimentoDadosSaudeEm { get; set; }
    public string TermosAceitosVersao { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public AthleteProfile? AthleteProfile { get; set; }
    public CoachProfile? CoachProfile { get; set; }
}

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() => Id = Guid.CreateVersion7();
    public ApplicationRole(string name) : this() => Name = name;
}

/// <summary>Perfil de atleta (1:1 opcional com o usuário).</summary>
public class AthleteProfile
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? Objetivo { get; set; }
    public NivelExperiencia? NivelExperiencia { get; set; }
    public Sexo? Sexo { get; set; }
    public decimal? PesoKg { get; set; }
    public string? ObservacoesSaude { get; set; }
}

/// <summary>Referências de zonas: uma linha por atleta por modalidade (§4.1, §4.7 b).</summary>
public class AthleteZones
{
    public Guid AthleteId { get; set; }
    public ApplicationUser Athlete { get; set; } = null!;
    public Modalidade Modalidade { get; set; } = Modalidade.Corrida;

    /// <summary>Corrida: pace de limiar em segundos por km.</summary>
    public int? PaceLimiarSegKm { get; set; }
    /// <summary>Ciclismo (futuro): FTP em watts.</summary>
    public int? FtpWatts { get; set; }
    /// <summary>Natação (futuro): CSS em segundos por 100 m.</summary>
    public int? CssSeg100m { get; set; }

    public int? FcLimiar { get; set; }
    public int? FcMax { get; set; }
    public int? FcRepouso { get; set; }
    public MetodoFc MetodoFc { get; set; } = MetodoFc.Limiar;

    /// <summary>Sobrescreve os limites do modelo padrão (jsonb, opcional).</summary>
    public ModeloZonas? Zonas { get; set; }

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
    public Guid? AtualizadoPorId { get; set; }
}

/// <summary>Perfil de treinador (1:1 opcional). Criado quando um Admin aprova a <see cref="SolicitacaoTreinador"/>.</summary>
public class CoachProfile
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? Bio { get; set; }
    public string? Cref { get; set; }
    public List<Modalidade> Modalidades { get; set; } = [Modalidade.Corrida];
    public string? Especialidades { get; set; }
    /// <summary>Código único e regenerável do link /convite/{codigo}.</summary>
    public string CodigoConvite { get; set; } = "";
    public bool AceitandoAlunos { get; set; } = true;
    /// <summary>Modelo de zonas padrão do treinador (jsonb). Nulo = ModeloZonas.Padrao().</summary>
    public ModeloZonas? ModeloZonasPadrao { get; set; }
    public string CorNoCalendario { get; set; } = "#FD5602";
}
