import { createBrowserRouter, type RouteObject } from 'react-router';
import { HomePage } from '../pages/HomePage';
import { NotFoundPage } from '../pages/NotFoundPage';
import { ResourceDetailPage } from '../pages/ResourceDetailPage';
import { ResourceFormPage } from '../pages/ResourceFormPage';
import { ResourceListPage } from '../pages/ResourceListPage';
import { DatabaseLayout, RootRedirect } from './Layout';

/** Baza jest pierwszym segmentem adresu: /:db/:resource/:id. */
export const routes: RouteObject[] = [
  { path: '/', element: <RootRedirect /> },
  {
    path: '/:db',
    element: <DatabaseLayout />,
    children: [
      { index: true, element: <HomePage /> },
      { path: ':resource', element: <ResourceListPage /> },
      { path: ':resource/new', element: <ResourceFormPage /> },
      { path: ':resource/:id', element: <ResourceDetailPage /> },
      { path: ':resource/:id/edit', element: <ResourceFormPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];

export const createRouter = () => createBrowserRouter(routes);
