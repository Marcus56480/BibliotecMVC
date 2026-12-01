using BibliotecMVC.Data;
using BibliotecMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BibliotecMVC.ViewModels;

namespace BibliotecMVC.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuarioController : Controller
{
    private readonly AppDbContext _context;

    // Permite acessar as informações do ambiente de aplicação, como o caminho da pasta wwwroot.
    private readonly IWebHostEnvironment _enviroment;
    private readonly IPasswordHasher<Usuario> _passwordHasher;

    public UsuarioController(AppDbContext context, IWebHostEnvironment enviroment, IPasswordHasher<Usuario> passwordHasher)
    {
        _context = context;
        _enviroment = enviroment;
        _passwordHasher = passwordHasher;
    }

    // Carrega os cursos cadastrado no banco de dados.
    // O Viewbag utiliza tipagem dinâmica, permitindo criar e acessar as propriedades sem precisar realizar uma conversão explícita de tipos
    private async Task CarregarCursos()
    {
        ViewBag.Cursos = await _context.Curso
            .OrderBy(c => c.Nome)
            .ToListAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Cadastrar()
    {
        // Carrega os cursos cadastrados
        await CarregarCursos();
        
        // Retorna a view com uma view model vazia
        // por boas praticas. é legal retornar a view model para garantir que o model seja inicializado
        return View(new CadastrarUsuarioViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(CadastrarUsuarioViewModel model)
    {
        if(model .TipoUsuario != "Aluno" && model.TipoUsuario != "Administrador")
        {
            ModelState.AddModelError("TipoUsuario", "Tipo de usuário inválido");
        }

        bool emailExiste = await _context.Usuario.AnyAsync(u => u.Email == model.Email);

        if (emailExiste)
        {
            ModelState.AddModelError("Email", "Este Email já está cadastrado");
        }

        // Valida campos especificos de aluno
        if (model.TipoUsuario == "Aluno")
        {
            // Valida se o campo está vazio ou se possui espaço em branco
            if (string.IsNullOrWhiteSpace(model.Matricula))
            {
                ModelState.AddModelError("Matricula", "Informe a matricula");
            }
            else
            {
                bool MatriculaExiste = await _context.Aluno.AnyAsync(a => a.Matricula == model.Matricula);

                if (MatriculaExiste)
                {
                    ModelState.AddModelError("Matricula", "Está matricula já está cadastrada");
                }
            }

            if (!model.DataNascimento.HasValue)
            {
                ModelState.AddModelError("DataNascimento", "Informe a data de nascimento");
            }

            // valida se a data cadastrada é maior do que atual
            else if (model.DataNascimento.Value >= DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida");
            }

            bool cursoExiste = await _context.Curso.AnyAsync(c => c.IdCurso == model.IdCurso);

            if (!cursoExiste)
            {
                ModelState.AddModelError("IdCurso", "Selecione um curso válido");
            }
        }
    }
}