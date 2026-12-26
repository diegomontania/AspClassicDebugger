using System;
using System.Collections.Generic;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

internal sealed class VariavelAsp : IVariavelAsp
{
    /// <summary>Nome, tipo, valor, atributos e o próprio objeto.</summary>
    private const uint Campos = 0x1F;
    private const uint BaseDecimal = 10;
    private const uint AtributoInvalido = 0x8;
    private const uint AtributoExpansivel = 0x10;

    /// <summary>Evita que um vetor enorme trave a janela de variáveis.</summary>
    private const int MaximoDeMembros = 1000;

    private static readonly Guid TodosOsMembros = new Guid("51973C55-CB0C-11d0-B5C9-00A0244A0E7A");

    private readonly InfoDePropriedade _info;

    private VariavelAsp(InfoDePropriedade info)
    {
        _info = info;
    }

    public string Nome => _info.Nome ?? string.Empty;
    public string Valor => _info.Valor ?? string.Empty;
    public string Tipo => _info.Tipo ?? string.Empty;
    public bool EhErro => (_info.Atributos & AtributoInvalido) != 0;
    public bool PossuiMembros => _info.Propriedade != null && (_info.Atributos & AtributoExpansivel) != 0;

    public static VariavelAsp Criar(IDebugProperty propriedade)
    {
        if (propriedade.GetPropertyInfo(Campos, BaseDecimal, out InfoDePropriedade info) < 0)
        {
            throw new DepuracaoException("O ASP não informou o valor.");
        }

        return new VariavelAsp(info);
    }

    public static IReadOnlyList<IVariavelAsp> ListarMembrosDe(IDebugProperty propriedade)
    {
        var membros = new List<IVariavelAsp>();
        Guid filtro = TodosOsMembros;
        if (propriedade.EnumMembers(Campos, BaseDecimal, ref filtro, out IEnumDebugPropertyInfo? lista) != 0 || lista == null)
        {
            return membros;
        }

        var item = new InfoDePropriedade[1];
        while (membros.Count < MaximoDeMembros && lista.Next(1, item, out uint obtidos) == 0 && obtidos == 1)
        {
            membros.Add(new VariavelAsp(item[0]));
            item[0] = default;
        }

        return membros;
    }

    public IReadOnlyList<IVariavelAsp> ListarMembros()
    {
        if (_info.Propriedade == null)
        {
            return Array.Empty<IVariavelAsp>();
        }

        return ListarMembrosDe(_info.Propriedade);
    }
}
