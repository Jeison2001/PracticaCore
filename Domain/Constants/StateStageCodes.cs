namespace Domain.Constants
{
    /// <summary>
    /// Códigos de Estado de Etapa (StateStage) tal como están registrados en la BD.
    /// </summary>
    public static class StateStageCodes
    {
        // Práctica Académica
        public const string PaInscripcionPendDoc       = "PA_INSCRIPCION_PEND_DOC";
        public const string PaInscripcionEnRevision    = "PA_INSCRIPCION_EN_REVISION";
        public const string PaInscripcionObservaciones = "PA_INSCRIPCION_OBSERVACIONES";
        public const string PaInscripcionAprobada      = "PA_INSCRIPCION_APROBADA";
        public const string PaInscripcionRechazada     = "PA_INSCRIPCION_RECHAZADA";
        public const string PaDesarrolloAprobada       = "PA_DESARROLLO_APROBADA";
        public const string PaInformeFinalEnRevision  = "PA_INFORME_FINAL_EN_REVISION";
        public const string PaAprobado                = "PA_APROBADO";

        // Propuesta (Proyecto de Grado — Fase Propuesta)
        public const string PgPropuestaInicial      = "PG_PROPUESTA_INICIAL";
        public const string PropRadicada            = "PROP_RADICADA";
        public const string PropPertinente         = "PROP_PERTINENTE";
        public const string PropNoPertinente        = "PROP_NO_PERTINENTE";

        // Anteproyecto (Proyecto de Grado — Fase Anteproyecto)
        public const string ApAprobado             = "AP_APROBADO";
        public const string ApPendienteDocumento   = "AP_PENDIENTE_DOCUMENTO";
        public const string ApRadicadoPendAsigEval = "AP_RADICADO_PEND_ASIG_EVAL";
        public const string ApConObservaciones     = "AP_CON_OBSERVACIONES";
        public const string ApEnEvaluacion         = "AP_EN_EVALUACION";

        // Proyecto Final
        public const string PfinfPendienteInforme      = "PFINF_PENDIENTE_INFORME";
        public const string PfinfRadicadoEnEvaluacion  = "PFINF_RADICADO_EN_EVALUACION";
        public const string PfinfInformeConObservaciones = "PFINF_INFORME_CON_OBSERVACIONES";
        public const string PfinfInformeAprobado       = "PFINF_INFORME_APROBADO";

        // Sustentación (Proyecto de Grado — Fase Sustentación)
        public const string SustPendienteProgramacion = "SUST_PENDIENTE_PROGRAMACION";
        public const string SustProgramada            = "SUST_PROGRAMADA";
        public const string SustAprobada              = "SUST_APROBADA";
        public const string SustNoAprobadaReintento   = "SUST_NO_APROBADA_REINTENTO";
        public const string SustReprobadaFinal        = "SUST_REPROBADA_FINAL";

        // Emprendimiento - Fase 1: Propuesta / Modelo de Negocio
        public const string EmpPropPendiente     = "EMP_PROP_PENDIENTE";
        public const string EmpPropRadicado      = "EMP_PROP_RADICADO";
        public const string EmpPropObservaciones = "EMP_PROP_OBSERVACIONES";
        public const string EmpPropAprobado      = "EMP_PROP_APROBADO";
        public const string EmpPropRechazado     = "EMP_PROP_RECHAZADO";

        // Emprendimiento - Fase 2: Plan de Negocios
        public const string EmpPlanPendiente     = "EMP_PLAN_PENDIENTE";
        public const string EmpPlanRadicado      = "EMP_PLAN_RADICADO";
        public const string EmpPlanObservaciones = "EMP_PLAN_OBSERVACIONES";
        public const string EmpPlanAprobado      = "EMP_PLAN_APROBADO";
        public const string EmpPlanRechazado     = "EMP_PLAN_RECHAZADO";
    }
}
