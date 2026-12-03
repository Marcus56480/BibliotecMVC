using BibliotecMVC.Data;
using BibliotecMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BibliotecMVC.ViewModels;
using System.Security.Claims;
using BibliotecMVC.ViewModel;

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
        if (model.TipoUsuario != "Aluno" && model.TipoUsuario != "Administrador")
        {
            ModelState.AddModelError("TipoUsuario", "Tipo de usuário inválido");
        }

        bool emailExiste = await _context.Usuario.AnyAsync(u => u.Email == model.Email);

        if (emailExiste)
        {
            ModelState.AddModelError("Email", "Este Email já está cadastrado");
        }

        // Valida campos especificos de aluno;
        if (model.TipoUsuario == "Aluno")
        {
            // Valida se o campo está vazio ou se possui espaço em branco;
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

            // valida se a data cadastrada é maior do que atual;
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

        // Valida os campos especificos do administrador;
        if (model.TipoUsuario == "Administrador")
        {
            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF.");
            }
            else
            {
                bool nifExiste = await _context.Administrador.AnyAsync(n => n.NIF == model.NIF);

                if (nifExiste)
                {
                    ModelState.AddModelError("NIF", "Este NIF já está cadastrado");
                }
            }
        }

        // Verificar a extensão da imagem;
        if (model.Foto != null)
        {
            // Obtém a extensão do arquivo e converte para letras minusculas
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            string[] extensoesPermitidas = { ".jpg", ".jpeg", ".png", "webp" };

            // Verifica se a extensão do arquivo está entre as permitidas;
            // Contains(extensão) - Verifica se determinado valor está dentro do array, retorna true or false;
            if (!extensoesPermitidas.Contains(extensao))
            {
                ModelState.AddModelError("Foto", "Formato de imagem invalido");
            }
        }

        // Verifica se existem erros de validação
        if (!ModelState.IsValid)
        {
            // Temos que carregar os curso novamente, pois o viewbag não mantém os dados entre as requisições;
            // Para preencher o select novamente, precisamos chamar CarregarCursos(); Novamente;
            await CarregarCursos();
            return View(model);
        }

        // cria um novo usuario
        Usuario usuario = new Usuario
        {
            Nome = model.Nome,
            Email = model.Email,
            DataCadastro = DateTime.Now,
            Excluido = false
        };

        // Gera o hash da senha
        usuario.Senha = _passwordHasher.HashPassword(usuario, model.Senha);

        // Verifica se uma foto foi enviada

        if (model.Foto != null)
        {
            // Define a pasta onde as fotos serão armazenadas
            // _environment.WebRootPath: Retorna o caminho físico do pasta wwwroot
            // Path.Combine(): Combina as partes do caminho, utilizando os separadores adequados do sistema operacional.
            // "igms", "usuarios" São as subpastas onde as imagens sarão armazenadas.
            var pasta = Path.Combine(_enviroment.WebRootPath, "imgs", "usuarios");

            // Cria a pasta caso ela não exista
            Directory.CreateDirectory(pasta);

            // Obtém a extensão da imagem (Que já validamos antes)
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            // Gera um nome unico para a imagem
            var nomeArquivo = Guid.NewGuid().ToString() + extensao;

            // Monta o caminho completo do arquivo
            var caminho = Path.Combine(pasta, nomeArquivo);

            // Salva a imagem
            // FileStream(): Classe utilizada para operações de leitura e escrita em arquivos
            // FileMode.Create: Cria um novo arquivo ou sobrescreve um arquivo existente 
            using (var stream = new FileStream(caminho, FileMode.Create))
            {
                // CopyToAsync(stream): Copia o conteúdo da foto (que o usuario enviou: model.foto) enviada para o arquivo
                await model.Foto.CopyToAsync(stream);
            }

            // Define o caminho da foto no banco de dados
            usuario.CaminhoFoto = "/imgs/usuarios/" + nomeArquivo;
        }

        // Adiciona o usuario ao contexto
        _context.Usuario.Add(usuario);

        // Cria o registro especifico do aluno
        if (model.TipoUsuario == "Aluno")
        {
            Aluno aluno = new Aluno
            {
                IdAlunoNavigation = usuario,
                Matricula = model.Matricula!,
                Celular = model.Celular,
                DataNascimento = model.DataNascimento!.Value,
                IdCurso = model.IdCurso!.Value,
                EmailVerificado = false
            };

            _context.Aluno.Add(aluno);
        }

        // Cria o registro especifico do adm
        if (model.TipoUsuario == "Administrador")
        {
            Administrador administrador = new Administrador
            {
                IdAdministradorNavigation = usuario,
                NIF = model.NIF!,
                NivelAcesso = 1
            };

            _context.Administrador.Add(administrador);
        }

        // Salva o usuario e seu respectivo perfil (adm ou Aluno)
        await _context.SaveChangesAsync();

        // Armazena uma mensagem temporaria de sucesso
        // Podemos estilizar depois
        TempData["Sucesso"] = "Usuario cadastrado com sucesso";

        return RedirectToAction("Index");
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? busca, int? idCurso, string? tipoUsuario, bool? excluido)
    {
        // Cria a consulta dos usuários e seus relacionamento (JOIN)
        var consulta = _context.Usuario
        // Carrega os dados do curso associado do aluno 
        // Include: Carrega um relacionamento direto da entidade principal (Usuario)
            .Include(u => u.Aluno)
            // ThenInclude(): Carrega um relacionamento da entidade incluida anteriormenre (aluno)
            .ThenInclude(a => a!.IdCursoNavigation)
            .Include(u => u.Administrador)
            // AsQueryable(): Permite construit a consulta antes de executá-la
            // Possibilita adicionar filtros, ordenações e outras condições antes da busca no banco de dados;
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            consulta = consulta.Where(u => u.Nome.Contains(busca) || u.Email.Contains(busca) || (u.Aluno != null && u.Aluno.IdCursoNavigation.Nome.Contains(busca)));
        }

        // Filtra pelo curso selecionado;
        if (idCurso.HasValue)
        {
            consulta = consulta.Where(u => u.Aluno != null && u.Aluno.IdCurso == idCurso.Value);
        }

        // Filtra pelo tipo de usuario;
        if (tipoUsuario == "Aluno")
        {
            consulta = consulta.Where(u => u.Aluno != null);
        }

        else if (tipoUsuario == "Administrador")
        {
            consulta = consulta.Where(u => u.Administrador != null);
        }

        // Filtra pelo status do usuario;
        if (excluido.HasValue)
        {
            consulta = consulta.Where(u => u.Excluido == excluido.Value);
        }

        // Carrega os cursos disponiveis para o filtro;
        await CarregarCursos();

        // Mantém os valores preenchidos nos campos de busca e filtros;
        ViewBag.busca = busca;
        ViewBag.IdCurso = idCurso;
        ViewBag.TipoUsuario = tipoUsuario;
        ViewBag.Excluido = excluido;

        // Executa a consulta e ordena os usuários pelo nome;
        var usuarios = await consulta
            .OrderBy(u => u.Nome)
            .ToListAsync();

        // Retorna a visualização da index (listagem de usuarios), com os usuarios encontrados (com filtro ou nõa);
        return View(usuarios);
    }

    [HttpPost]
    public async Task<IActionResult> Excluir(int id)
    {
        // Obtém o id do usuário autenticado
        var idUsuarioLogado = User.FindFirstValue(ClaimTypes.NameIdentifier);

        // Impede que o adm exlua a propria conta
        if (idUsuarioLogado == id.ToString())
        {
            TempData["Erro"] = "Você não pode excluir sua propria conta";

            return RedirectToAction("Index");
        }
        // Busca usuario pelo id
        var usuario = await _context.Usuario.FirstOrDefaultAsync(u => u.IdUsuario == id);

        // Verifica se o usuario existe
        if (usuario == null)
        {
            return NotFound();
        }

        // Realiza a exclusão logica do usuario
        usuario.Excluido = true;

        // Salva a alteração no banco de dados
        await _context.SaveChangesAsync();

        // Define mensagem de sucesso 
        TempData["Sucesso"] = "Usuario excluido com sucesso";

        // Redireciona para a listagem de usuarios
        return RedirectToAction("Index");
    }

    // Carrega o formulario de edição do usuario
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        // Busca o usuario e seus relacionamentos 
        var usuario = await _context.Usuario
            .Include(u => u.Aluno)
            .Include(u => u.Administrador)
            .FirstOrDefaultAsync(u => u.IdUsuario == id);

        // Verifica se o usuario existe 
        if (usuario == null)
        {
            return NotFound();
        }

        // Carrega os cursos disponiveis
        await CarregarCursos();

        var model = new EditarUsuarioViewModel
        {
            IdUsuario = usuario.IdUsuario,
            Nome = usuario.Nome,
            Email = usuario.Email,
            CaminhoFoto = usuario.CaminhoFoto,
            TipoUsuario = usuario.Administrador != null
                ? "Administrador"
                : "Aluno",
            Celular = usuario.Aluno?.Celular,
            DataNascimento = usuario.Aluno?.DataNascimento,
            Matricula = usuario.Aluno?.Matricula,
            IdCurso = usuario.Aluno?.IdCurso,
            NIF = usuario.Administrador?.NIF
        };

        return View(model);
    }

    // Atualiza as informações do usuario
    [HttpPost]
    public async Task<IActionResult> Editar(EditarUsuarioViewModel model)
    {
        // Busca o usuario e seus relacionamentos 
        var usuario = await _context.Usuario
            .Include(u => u.Aluno)
            .Include(u => u.Administrador)
            .FirstOrDefaultAsync(u => u.IdUsuario == model.IdUsuario);

        // Verifica se o usuario existe 
        if (usuario == null)
        {
            return NotFound();
        }

        // Obtém o tipo de usuario diretamente do banco de dados
        model.TipoUsuario = usuario.Administrador != null
            ? "Administrador"
            : "Aluno";

        // Mantém o caminho da foto atual
        model.CaminhoFoto = usuario.CaminhoFoto;

        // Verifica se o e-mail pertence a outro usuário
        bool emailExiste = await _context.Usuario
            .AnyAsync(u =>
            u.Email == model.Email && u.IdUsuario != model.IdUsuario
            );

        if (emailExiste)
        {
            ModelState.AddModelError("Email", "Este e-mail já está cadastrado");
        }

        // Válida os dados especificos do aluno
        if (usuario.Aluno != null)
        {
            if (string.IsNullOrWhiteSpace(model.Matricula))
            {
                ModelState.AddModelError("Matricula", "Informe a matricula");
            }
            else
            {
                // Verifica se a matricula perntece a outro aluno
                bool MatriculaExiste = await _context.Aluno
                    .AnyAsync(a => a.Matricula == model.Matricula && a.IdAluno != model.IdUsuario);

                if (MatriculaExiste)
                {
                    ModelState.AddModelError("Matricula", "Está matricula já está cadastrada");
                }
            }

            // Valida a data de nascimento
            if (!model.DataNascimento.HasValue)
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida");
            }

            else if (model.DataNascimento.Value >= DateOnly.FromDateTime(DateTime.Now))
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida");
            }

            // Verifica se o curso selecionado existe 
            bool cursoExiste = await _context.Curso.AnyAsync(c => c.IdCurso == model.IdCurso);

            if (!cursoExiste)
            {
                ModelState.AddModelError("IdCurso", "Selecione um curso válido");
            }
        }

        // Valida os dados especificos do administrador
        if (usuario.Administrador != null)
        {
            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF");
            }

            else
            {
                // Verifica se o nif pertence a outro administrador
                bool nifExiste = await _context.Administrador
                    .AnyAsync(a =>
                    a.NIF == model.NIF &&
                    a.IdAdministrador != model.IdUsuario
                );

                if (nifExiste)
                {
                    ModelState.AddModelError("NIF", "Este NIF já está cadastrado");
                }
            }
        }

        // Verificar a extensão da imagem;
        if (model.Foto != null)
        {
            // Obtém a extensão do arquivo e converte para letras minusculas
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            string[] extensoesPermitidas = { ".jpg", ".jpeg", ".png", "webp" };

            // Verifica se a extensão do arquivo está entre as permitidas;
            // Contains(extensão) - Verifica se determinado valor está dentro do array, retorna true or false;
            if (!extensoesPermitidas.Contains(extensao))
            {
                ModelState.AddModelError("Foto", "Formato de imagem invalido");
            }
        }

        // Verifica se existem erros de validação
        if (!ModelState.IsValid)
        {
            // Temos que carregar os cursos novamente, pois o viewbag não mantém os dados entre as requisições;
            // Para preencher o select novamente, precisamos chamar CarregarCursos(); Novamente;
            await CarregarCursos();
            return View(model);
        }

        // Atualiza os dados do usuário
        usuario.Nome = model.Nome;
        usuario.Email = model.Email;

        // Atualiza a senha somente se uma nova senha for informada
        if (!string.IsNullOrWhiteSpace(model.Senha))
        {
            usuario.Senha = _passwordHasher.HashPassword(usuario, model.Senha);
        }

        // Atualiza dados especificos do aluno
        if (usuario.Aluno != null)
        {
            usuario.Aluno.Celular = model.Celular;
            usuario.Aluno.DataNascimento = model.DataNascimento!.Value;
            usuario.Aluno.Matricula = model.Matricula!;
            usuario.Aluno.IdCurso = model.IdCurso!.Value;
        }

        // Atualiza dados especificos do ADM
        if (usuario.Administrador != null)
        {
            usuario.Administrador.NIF = model.NIF!;
        }

        // Verifica se uma foto foi enviada

        if (model.Foto != null)
        {
            var pasta = Path.Combine(_enviroment.WebRootPath, "imgs", "usuarios");

            Directory.CreateDirectory(pasta);

            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            var nomeArquivo = Guid.NewGuid().ToString() + extensao;

            var caminho = Path.Combine(pasta, nomeArquivo);

            using (var stream = new FileStream(caminho, FileMode.Create))
            {

                await model.Foto.CopyToAsync(stream);
            }

            usuario.CaminhoFoto = "/imgs/usuarios/" + nomeArquivo;
        }

        // Salva as alterações no banco de dados
        await _context.SaveChangesAsync();

        TempData["Sucesso"] = "Usuario atualizado com sucesso";

        // Retorna para a listagem de usuários
        return RedirectToAction("Index");
    }

}