namespace BelzontAdr
{
    /// <summary>Regulatory family for <see cref="ADRTrafficSignMarkerData"/>.</summary>
    public enum TrafficSignGroup : byte
    {
        None = 0,
        Warning = 1,
    }

    /// <summary>How <see cref="ADRTrafficSignMarkerData.conditionAnchor"/> should be read.</summary>
    public enum TrafficSignAnchorKind : byte
    {
        Node = 0,
        EdgeCurve = 1,
        ChainMeter = 2,
    }

    /// <summary>Which reference column formats WarningSign preset labels in UI (doc 16).</summary>
    public enum TrafficSignReferenceSystem : byte
    {
        Mbst = 0,
        Mutcd = 1,
        Vienna = 2,
    }

    /// <summary>Canonical MBST Série A warning plates in v1 scope (doc 16).</summary>
    public enum MbstWarningSignCode : int
    {
        None = 0,
        Unknown = 1,

        A1a_CurvaAcentuadaEsquerda = 10,
        A1b_CurvaAcentuadaDireita = 11,
        A2a_CurvaEsquerda = 12,
        A2b_CurvaDireita = 13,
        A3a_PistaSinuosaEsquerda = 14,
        A5a_SCurvaEsquerda = 15,
        A5b_SCurvaDireita = 16,
        A3b_PistaSinuosaDireita = 17,
        A4a_CurvaAcentuadaSEsquerda = 18,
        A4b_CurvaAcentuadaSDireita = 19,
        A6a_CruzamentoVias = 20,
        A6b_CruzamentoComplexo = 21,
        A7a_ViaLateralEsquerda = 22,
        A7b_ViaLateralDireita = 23,
        A8_IntersecaoT = 24,
        A9_BifurcacaoY = 25,
        A10a_EntroncamentoObliquoEsquerda = 26,
        A10b_EntroncamentoObliquoDireita = 27,
        A11a_JuncoesSucessivasEsquerdaPrimeiro = 28,
        A11b_JuncoesSucessivasDireitaPrimeiro = 29,
        A11c_JuncoesSucessivasEsquerda = 35,
        A11d_JuncoesSucessivasDireita = 36,
        A12_Rotatoria = 30,
        A13a_ConfluenciaEsquerda = 31,
        A13b_ConfluenciaDireita = 32,
        A14_Semaforo = 33,
        A15_ParadaObrigatoriaAdiante = 34,
        A20a_DecliveAcentuado = 40,
        A20b_AcliveAcentuado = 41,
        A21a_EstreitamentoCentro = 42,
        A21b_EstreitamentoEsquerda = 43,
        A21c_EstreitamentoDireita = 44,
        A22_Ponte = 45,
        A25_MaoDuplaAdiante = 46,
        A21d_AlargamentoEsquerda = 47,
        A21e_AlargamentoDireita = 48,
        A21f_AlargamentoCentro = 49,
        A32a_TransitoPedestres = 50,
        A32b_PassagemPedestres = 51,
        A39_FerroviaSemBarreira = 60,
        A40_FerroviaComBarreira = 61,
        A16_BondeVLT = 62,
        A45_SemSaida = 73,
        A42a_InicioPistaDupla = 70,
        A42b_FimPistaDupla = 71,
        A42c_PistaDividida = 72,
        A42d_FimPistaDividida = 74,
    }

    /// <summary>Catalog caps and shipped v1 plate inventory (RefsLibrary 16).</summary>
    public static class MbstWarningSignRegistry
    {
        /// <summary>Distinct MBST plates in v1 detector scope (excludes <see cref="MbstWarningSignCode.None"/> / Unknown).</summary>
        public const int ShippedV1PlateCount = 47;

        public const int MaxCatalogPresets = ShippedV1PlateCount * 3;

        public static bool IsShippedV1Code(int signCode)
        {
            if (signCode <= 1)
            {
                return false;
            }

            return System.Enum.IsDefined(typeof(MbstWarningSignCode), signCode);
        }
    }
}