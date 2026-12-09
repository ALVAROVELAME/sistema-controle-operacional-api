using Microsoft.EntityFrameworkCore;
using SistemaControleOperacionalApi.Data;
using SistemaControleOperacionalApi.DTOs.Usuarios;
using SistemaControleOperacionalApi.Exceptions;
using SistemaControleOperacionalApi.Models;
using SistemaControleOperacionalApi.Repositories;

namespace SistemaControleOperacionalApi.Services;

public sealed class UsuarioService
{
    private readonly AppDbContext _db;
    private readonly UsuarioRepository _usuarioRepo;
    private readonly CadastroPendenteRepository _cadastroRepo;
    private readonly PasswordHasher _hasher;
    private readonly IEmailService _email;

    public UsuarioService(
        AppDbContext db,
        UsuarioRepository usuarioRepo,
        CadastroPendenteRepository cadastroRepo,
        PasswordHasher hasher,
        IEmailService email)
    {
        _db = db;
        _usuarioRepo = usuarioRepo;
        _cadastroRepo = cadastroRepo;
        _hasher = hasher;
        _email = email;
    }

    public async Task<CadastroPendente> CadastrarAsync(UsuarioCadastroDTO dto)
    {
        if (await _usuarioRepo.FindByEmailAsync(dto.Email) is not null)
            throw new ConflictException("Email ja cadastrado");

        if (await _cadastroRepo.FindByEmailAsync(dto.Email) is not null)
            throw new ConflictException("Email aguardando confirmacao");

        var senhaHash = _hasher.Hash(dto.Senha);
        var token = Guid.NewGuid().ToString();

        var cadastro = new CadastroPendente(dto.Nome, dto.Email, senhaHash, token);
        var salvo = await _cadastroRepo.AddAsync(cadastro);

        await _email.EnviarEmailConfirmacaoAsync(salvo.Email, salvo.Nome, salvo.TokenConfirmacao);
        return salvo;
    }

    public async Task ExcluirContaAsync(Usuario usuario, string senha)
    {
        if (!_hasher.Verify(senha, usuario.SenhaHash))
            throw new ArgumentException("Senha incorreta. Exclusao cancelada.");

        await using var transacao = await _db.Database.BeginTransactionAsync();
        await _db.PomodoroEventos.Where(p => p.UsuarioId == usuario.Id).ExecuteDeleteAsync();
        await _db.Tarefas.Where(t => t.UsuarioId == usuario.Id).ExecuteDeleteAsync();
        await _db.CadastrosPendentes.Where(c => c.Email == usuario.Email).ExecuteDeleteAsync();
        _db.Usuarios.Remove(usuario);
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();
    }
}
