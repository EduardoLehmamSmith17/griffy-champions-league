/**
 * Shared user-facing messages (pt-BR). Error codes mirror Griffy.Api.Errors.ErrorCatalog (C#);
 * a .NET test reads this file to keep both sides in sync.
 *
 * Rule: users always see a friendly message; errors also tell them how to get help (reference code).
 * Technical details stay in the API log, identified by the same reference.
 */
export const errorMessages = {
  validation_failed: 'Alguns dados precisam de ajuste. Revise os campos destacados.',
  not_found: 'Não encontramos este item. Ele pode ter sido removido; atualize a página.',
  conflict: 'Não foi possível salvar: os dados entram em conflito com um registro existente.',
  bad_request: 'Não conseguimos entender a solicitação. Atualize a página e tente novamente.',
  unauthorized: 'Acesso não autorizado. Confira o token local em Configurações.',
  unexpected_error: 'Algo deu errado do nosso lado. Tente novamente em instantes.',
  too_many_requests: 'Muitas solicitações em pouco tempo. Aguarde um minuto e tente de novo.',
  unavailable: 'Um serviço necessário não respondeu. Confira se ele está ligado e tente de novo.',
  network_error: 'Não foi possível falar com a API local. Verifique se ela está rodando.',
} as const;

export type ErrorCode = keyof typeof errorMessages;

export function isErrorCode(value: unknown): value is ErrorCode {
  return typeof value === 'string' && value in errorMessages;
}

/** Guidance appended to errors so the user knows how to get help. */
export function supportHint(reference?: string | null): string {
  return reference
    ? `Se o problema continuar, entre em contato com o suporte informando o código ${reference}.`
    : 'Se o problema continuar, entre em contato com o suporte.';
}

/** Success messages for common actions (toasts). Keep them short and specific. */
export const successMessages = {
  saved: 'Alterações salvas com sucesso.',
  created: 'Cadastro criado com sucesso.',
  deleted: 'Removido com sucesso.',
  archived: 'Arquivado. Some das listas e do site, mas nada foi apagado.',
  restored: 'Restaurado. Voltou a aparecer nas listas.',
  imported: 'Importação concluída com sucesso.',
  uploaded: 'Imagem enviada com sucesso.',
  published: 'Publicação feita com sucesso: o site já mostra os dados novos.',
  tokenSaved: 'Token salvo neste navegador.',
  drawPrepared: 'Sorteio preparado: compromisso publicado. Abra o modo apresentação quando quiser.',
  drawConfirmed: 'Sorteio confirmado: semente revelada e resultado publicado.',
  drawRedone: 'Sorteio desfeito. Prepare o novo sorteio oficial; o anterior fica público como substituído.',
  drawCancelled: 'Sorteio cancelado. O compromisso fica visível no histórico público.',
  registrationReopened:
    'Inscrições reabertas. Ajuste os inscritos, feche as inscrições de novo e faça o novo sorteio.',
  seasonFrozen: 'Inscrições fechadas e regras congeladas.',
  fixturesGenerated: 'Calendário gerado e publicado.',
  resultSaved: 'Resultado salvo e publicado. A tabela já foi atualizada.',
  walkoverApplied: 'WO aplicado e publicado com o motivo.',
  knockoutGenerated: 'Mata-mata gerado pelo cruzamento 1º x 2º e publicado.',
  seasonClosed: 'Campeonato encerrado. Os títulos já estão no Hall da Fama.',
  seasonReopened: 'Campeonato reaberto. Os títulos foram revogados com o motivo público.',
  punishmentApplied: 'Punição aplicada e publicada com o motivo.',
  participantExcluded: 'Jogador excluído: os jogos restantes viraram WO para os adversários.',
  matchVoided: 'Partida anulada. O motivo aparece no histórico público.',
} as const;

export type SuccessKey = keyof typeof successMessages;
