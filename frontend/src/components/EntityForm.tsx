import {
  Alert,
  Button,
  Checkbox,
  Group,
  NumberInput,
  Select,
  SimpleGrid,
  Stack,
  Textarea,
  TextInput,
} from '@mantine/core';
import { DateInput, DateTimePicker } from '@mantine/dates';
import { useEffect, useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import type { FieldDef, FormValues } from '../resources/types';
import { applyServerErrors } from './formValues';
import { RefMultiSelect, RefSelect } from './References';

const today = () => new Date().toISOString().slice(0, 10);

interface EntityFormProps {
  fields: FieldDef[];
  initialValues: FormValues;
  submitLabel: string;
  onSubmit: (values: FormValues) => Promise<unknown>;
  onCancel?: () => void;
  onDirtyChange?: (dirty: boolean) => void;
  /** Mapowanie kluczy błędów serwera na nazwy pól (np. "time.minute" → "minute"). */
  errorAliases?: Record<string, string>;
  disabled?: boolean;
  columns?: number;
}

export function EntityForm({
  fields,
  initialValues,
  submitLabel,
  onSubmit,
  onCancel,
  onDirtyChange,
  errorAliases,
  disabled,
  columns = 2,
}: EntityFormProps) {
  const form = useForm<FormValues>({ defaultValues: initialValues, mode: 'onTouched' });
  const { control, handleSubmit, setError, watch, setValue, formState } = form;
  const values = watch();
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => onDirtyChange?.(formState.isDirty), [formState.isDirty, onDirtyChange]);

  // Zmiana pola nadrzędnego czyści pola zależne (np. kolejka po zmianie ligi).
  const previous = useRef(values);
  useEffect(() => {
    for (const field of fields) {
      if (field.dependsOn?.some((dep) => previous.current[dep] !== values[dep]) && values[field.name] !== null) {
        setValue(field.name, null, { shouldDirty: true });
      }
    }
    previous.current = values;
  }, [fields, values, setValue]);

  const submit = handleSubmit(async (formValues) => {
    setSubmitError(null);
    try {
      await onSubmit(formValues);
    } catch (error) {
      const unmatched = applyServerErrors(error, fields, setError, errorAliases);
      const message = error instanceof Error ? error.message : 'Nie udało się zapisać danych.';
      setSubmitError([message, ...unmatched].join(' '));
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        {submitError && (
          <Alert color="red" title="Nie zapisano zmian" role="alert">
            {submitError}
          </Alert>
        )}
        <SimpleGrid cols={{ base: 1, sm: columns }}>
          {fields.map((field) => (
            <Controller
              key={field.name}
              name={field.name}
              control={control}
              rules={rulesFor(field)}
              render={({ field: input, fieldState }) => (
                <FieldInput
                  field={field}
                  value={input.value}
                  onChange={input.onChange}
                  onBlur={input.onBlur}
                  error={fieldState.error?.message}
                  values={values}
                />
              )}
            />
          ))}
        </SimpleGrid>
        <Group justify="flex-end">
          {onCancel && (
            <Button variant="default" onClick={onCancel}>
              Anuluj
            </Button>
          )}
          <Button type="submit" loading={formState.isSubmitting} disabled={disabled}>
            {submitLabel}
          </Button>
        </Group>
      </Stack>
    </form>
  );
}

function rulesFor(field: FieldDef) {
  return {
    validate: (value: unknown) => {
      const empty = value === null || value === undefined || value === '';
      if (field.required && empty) return 'Pole jest wymagane.';
      if (empty) return true;
      if (field.type === 'number') {
        const n = Number(value);
        if (!Number.isInteger(n)) return 'Podaj liczbę całkowitą.';
        if (field.min !== undefined && n < field.min) return `Wartość nie może być mniejsza niż ${field.min}.`;
        if (field.max !== undefined && n > field.max) return `Wartość nie może być większa niż ${field.max}.`;
      }
      if (typeof value === 'string') {
        if (field.maxLength && value.trim().length > field.maxLength) return `Najwyżej ${field.maxLength} znaków.`;
        if (field.pattern && !field.pattern.value.test(value.trim())) return field.pattern.message;
        if (field.type === 'text' && field.required && value.trim() === '') return 'Pole nie może być puste.';
        if (field.type === 'money' && !/^\d{1,10}\.\d{2}$/.test(value.trim()))
          return 'Kwota w formacie 1234.50 (dokładnie dwie cyfry po kropce).';
        if (field.notFuture && value > today()) return 'Data nie może być z przyszłości.';
      }
      return true;
    },
  };
}

interface FieldInputProps {
  field: FieldDef;
  value: unknown;
  onChange: (value: unknown) => void;
  onBlur: () => void;
  error?: string;
  values: FormValues;
}

export function FieldInput({ field, value, onChange, onBlur, error, values }: FieldInputProps) {
  const common = { label: field.label, withAsterisk: field.required, error, description: field.description, onBlur };
  switch (field.type) {
    case 'textarea':
      return <Textarea {...common} value={String(value ?? '')} onChange={(e) => onChange(e.currentTarget.value)} autosize minRows={2} />;
    case 'number':
      return (
        <NumberInput
          {...common}
          value={value === null || value === undefined ? '' : (value as number | string)}
          onChange={(v) => onChange(v)}
          allowDecimal={false}
          min={field.min}
          max={field.max}
        />
      );
    case 'money':
      return <TextInput {...common} value={String(value ?? '')} onChange={(e) => onChange(e.currentTarget.value)} placeholder="np. 120000.00" inputMode="decimal" />;
    case 'date':
      return (
        <DateInput
          {...common}
          value={(value as string | null) ?? null}
          onChange={(v) => onChange(v)}
          valueFormat="DD.MM.YYYY"
          clearable={!field.required}
          maxDate={field.notFuture ? today() : undefined}
        />
      );
    case 'datetime':
      return (
        <DateTimePicker
          {...common}
          value={(value as string | null) ?? null}
          onChange={(v) => onChange(v)}
          valueFormat="DD.MM.YYYY HH:mm"
          clearable={!field.required}
        />
      );
    case 'select': {
      const options = field.dynamicOptions?.(values) ?? field.options ?? [];
      return (
        <Select
          {...common}
          data={options}
          value={(value as string | null) ?? null}
          onChange={(v) => onChange(v)}
          clearable={!field.required}
          searchable={options.length > 8}
          nothingFoundMessage="Brak opcji"
        />
      );
    }
    case 'ref':
      return <RefSelect field={field} values={values} value={(value as string | null) ?? null} onChange={onChange} error={error} />;
    case 'refs':
      return <RefMultiSelect field={field} value={(value as string[]) ?? []} onChange={onChange} error={error} />;
    case 'checkbox':
      return <Checkbox mt="lg" label={field.label} checked={Boolean(value)} onChange={(e) => onChange(e.currentTarget.checked)} error={error} />;
    default:
      return (
        <TextInput
          {...common}
          value={String(value ?? '')}
          onChange={(e) => onChange(field.upperCase ? e.currentTarget.value.toUpperCase() : e.currentTarget.value)}
          maxLength={field.maxLength ? field.maxLength + 20 : undefined}
        />
      );
  }
}
