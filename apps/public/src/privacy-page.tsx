import type { ReactNode } from 'react';
import { Card, PageHeader } from '@griffy/ui';
import { useManifest } from './data';
import type { PublicPage } from './navigation';

const RETENTION_DAYS = 180;

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card className="flex flex-col gap-2 text-sm text-charcoal-200">
      <h2 className="font-display text-lg font-semibold text-charcoal-50">{title}</h2>
      {children}
    </Card>
  );
}

/** E8 (LGPD): privacy policy. Plain text only; the contact comes from the published manifest. */
export function PrivacyPage({ page }: { page: PublicPage }) {
  const manifest = useManifest();
  const league = manifest.data?.league;
  const instagram = league?.instagram ?? null;
  const email = league?.contactEmail ?? null;
  const name = league?.name ?? 'a liga';

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <div className="flex flex-col gap-4" data-testid="privacy-policy">
        <Section title="Quem cuida dos dados">
          <p>
            O organizador de {name} decide o que é guardado e publicado. Este site não tem login, não usa
            cookies de rastreamento nem ferramentas de análise.
          </p>
        </Section>
        <Section title="O que fica público">
          <p>
            Nome de exibição, foto, clube, plataformas, os IDs de jogo que a pessoa autorizou mostrar, times
            de Ultimate Team e Pro Clubs, inscrições, placares, estatísticas e títulos. Isso é a história da
            liga e fica no site enquanto ela existir.
          </p>
        </Section>
        <Section title="O que nunca é publicado">
          <p>
            Nome completo, observações do organizador, IDs sem autorização, prints de placar, de elenco e de
            súmula, links de gravação e os envios feitos pelos links de convite. Nos envios, o endereço IP é
            guardado só como um código irreversível, para limitar abusos.
          </p>
          <p>
            Prints e links de gravação ficam guardados até {RETENTION_DAYS} dias depois que o campeonato
            termina, para resolver contestações, e então são apagados. O resultado oficial e o histórico
            público de correções continuam.
          </p>
        </Section>
        <Section title="Seguir jogadores e campeonatos">
          <p>
            O botão &quot;Seguir&quot; guarda só os códigos públicos escolhidos, neste navegador. Nada é
            enviado para nenhum servidor; limpar os dados do navegador apaga a lista.
          </p>
        </Section>
        <Section title="Seus direitos (LGPD)">
          <p>
            Você pode pedir uma cópia de tudo o que a liga guarda sobre você, a correção de um dado ou a
            exclusão. Na exclusão, nome, foto, IDs, times e prints são apagados e você passa a aparecer como
            &quot;Participante removido&quot;; os placares e títulos ficam, para não mudar as tabelas dos
            outros participantes.
          </p>
          <p data-testid="privacy-contact">
            Peça pelo{' '}
            {instagram ? (
              <a
                href={`https://instagram.com/${instagram}`}
                target="_blank"
                rel="noreferrer noopener"
                className="text-gold-300 underline"
              >
                Instagram @{instagram}
              </a>
            ) : (
              'Instagram da liga'
            )}
            {email ? (
              <>
                {' '}
                ou pelo e-mail{' '}
                <a href={`mailto:${email}`} className="text-gold-300 underline">
                  {email}
                </a>
              </>
            ) : null}
            . Respondemos em até 15 dias.
          </p>
        </Section>
      </div>
    </>
  );
}
