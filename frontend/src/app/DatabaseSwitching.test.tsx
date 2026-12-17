import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { server } from '../test/setup';
import { renderApp } from '../test/renderApp';

describe('przełączanie bazy', () => {
  it('pokazuje dane wybranej bazy i po przełączeniu wczytuje dane innej bazy', async () => {
    const user = userEvent.setup();
    const { router } = renderApp('/relational/teams');

    expect(await screen.findByText('Legia Warszawa')).toBeInTheDocument();
    expect(screen.queryByText('Lech Poznań')).not.toBeInTheDocument();

    await user.click(screen.getByText('MongoDB'));

    expect(await screen.findByText('Lech Poznań')).toBeInTheDocument();
    expect(screen.queryByText('Legia Warszawa')).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/mongodb/teams');
  });

  it('ze szczegółów rekordu przechodzi do listy tej samej sekcji, bo identyfikatory są lokalne', async () => {
    const user = userEvent.setup();
    const { router } = renderApp('/relational/teams');
    await user.click(await screen.findByText('Legia Warszawa'));
    await waitFor(() => expect(router.state.location.pathname).toMatch(/^\/relational\/teams\/\w+$/));

    await user.click(screen.getByText('MongoDB'));
    await waitFor(() => expect(router.state.location.pathname).toBe('/mongodb/teams'));
  });

  it('zapamiętuje ostatnio wybraną bazę', async () => {
    const user = userEvent.setup();
    renderApp('/relational');
    await user.click(await screen.findByText('MongoDB'));
    await waitFor(() => expect(localStorage.getItem('football.database')).toBe('mongodb'));
  });

  it('nieznana baza w adresie prowadzi do bazy domyślnej', async () => {
    const { router } = renderApp('/nieznana/teams');
    await waitFor(() => expect(router.state.location.pathname).toBe('/relational'));
  });

  it('ostrzega, gdy serwis zgłasza inną bazę niż wybrana', async () => {
    server.use(http.get('*/db/relational/api/v1/info', () => HttpResponse.json({ database: 'mongodb', apiVersion: 'v1' })));
    renderApp('/relational');
    expect(await screen.findByText('Relacyjna: baza niezgodna')).toBeInTheDocument();
  });
});

describe('formularz', () => {
  it('wyświetla błąd serwera przy właściwym polu', async () => {
    server.use(
      http.post('*/db/relational/api/v1/countries', () =>
        HttpResponse.json(
          { code: 'conflict', message: 'Kraj o tym kodzie już istnieje.', errors: { isoCode: ['Kod jest zajęty.'] } },
          { status: 409 },
        ),
      ),
    );
    const user = userEvent.setup();
    renderApp('/relational/countries/new');
    await user.type(await screen.findByLabelText(/Nazwa/), 'Polska');
    await user.type(screen.getByLabelText(/Kod ISO/), 'pl');
    await user.click(screen.getByRole('button', { name: 'Dodaj' }));

    expect(await screen.findByText('Kod jest zajęty.')).toBeInTheDocument();
    expect(screen.getByText('Nie zapisano zmian')).toBeInTheDocument();
  });

  it('nie wysyła formularza z pustymi polami wymaganymi', async () => {
    const user = userEvent.setup();
    renderApp('/relational/countries/new');
    await user.click(await screen.findByRole('button', { name: 'Dodaj' }));
    expect(await screen.findAllByText('Pole jest wymagane.')).toHaveLength(2);
  });

  it('po zapisie przechodzi do szczegółów nowego rekordu w tej samej bazie', async () => {
    const user = userEvent.setup();
    const { router } = renderApp('/mongodb/countries/new');
    await user.type(await screen.findByLabelText(/Nazwa/), 'Niemcy');
    await user.type(screen.getByLabelText(/Kod ISO/), 'de');
    await user.click(screen.getByRole('button', { name: 'Dodaj' }));

    await waitFor(() => expect(router.state.location.pathname).toMatch(/^\/mongodb\/countries\/65a/));
    expect(await screen.findByRole('heading', { name: 'Niemcy (DE)' })).toBeInTheDocument();
  });
});
