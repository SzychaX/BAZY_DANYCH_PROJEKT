import { Button, Stack, Text, Title } from '@mantine/core';
import { Link, useParams } from 'react-router';

export function NotFoundPage() {
  const { db } = useParams();
  return (
    <Stack align="flex-start">
      <Title order={2}>Nie znaleziono strony</Title>
      <Text c="dimmed">Adres nie odpowiada żadnemu ekranowi aplikacji.</Text>
      <Button component={Link} to={db ? `/${db}` : '/'} variant="light">
        Przejdź do strony startowej
      </Button>
    </Stack>
  );
}
