-- Gives an institute the starting subjects and topics for each exam family. Safe to run again: a
-- subject or topic that already exists is left alone, and one that was removed comes back.
-- fn_tenants_create calls this for a new institute.
select app_drop_routine('sp_taxonomy_seed_defaults');

create procedure sp_taxonomy_seed_defaults(p_tenant_id uuid)
language plpgsql
as $$
declare
    v_physics text[] := array[
        'Units and measurements', 'Kinematics', 'Laws of Motion', 'Work, energy and power', 'Rotational motion',
        'Gravitation', 'Properties of matter', 'Thermodynamics', 'Kinetic theory', 'Oscillations and waves',
        'Electrostatics', 'Current electricity', 'Magnetism', 'Electromagnetic induction', 'Alternating current',
        'Optics', 'Modern physics', 'Semiconductors'];
    v_chemistry text[] := array[
        'Some basic concepts', 'Atomic structure', 'Chemical Bonding', 'Thermodynamics', 'Chemical equilibrium',
        'Ionic Equilibrium', 'Electrochemistry', 'Chemical kinetics', 'Periodic table', 'Coordination compounds',
        'Hydrocarbons', 'Organic: reaction intermediates', 'Biomolecules'];
    v_quant text[] := array[
        'Percentages', 'Profit and loss', 'Simple and compound interest', 'Averages', 'Time and work',
        'Time, speed and distance', 'Ratio and proportion', 'Number system', 'Algebra', 'Geometry', 'Mensuration'];
    v_defs jsonb;
    v_def jsonb;
    v_subject_id uuid;
    v_order integer := 0;
begin
    v_defs := jsonb_build_array(
        jsonb_build_object('family', 'jee', 'subject', 'Physics', 'topics', to_jsonb(v_physics)),
        jsonb_build_object('family', 'jee', 'subject', 'Chemistry', 'topics', to_jsonb(v_chemistry)),
        jsonb_build_object('family', 'jee', 'subject', 'Mathematics', 'topics', jsonb_build_array(
            'Sets and relations', 'Quadratic Equations', 'Complex numbers', 'Sequences and series',
            'Permutations and combinations', 'Binomial theorem', 'Matrices and determinants', 'Probability',
            'Trigonometry', 'Straight lines', 'Circles', 'Conic sections', 'Limits and continuity', 'Calculus',
            'Differential equations', 'Vectors', 'Three-dimensional geometry')),
        jsonb_build_object('family', 'neet', 'subject', 'Physics', 'topics', to_jsonb(v_physics)),
        jsonb_build_object('family', 'neet', 'subject', 'Chemistry', 'topics', to_jsonb(v_chemistry)),
        jsonb_build_object('family', 'neet', 'subject', 'Botany', 'topics', jsonb_build_array(
            'Cell: the unit of life', 'Cell cycle and division', 'Plant kingdom', 'Morphology of flowering plants',
            'Anatomy of flowering plants', 'Photosynthesis', 'Respiration in plants', 'Plant growth and development',
            'Sexual reproduction in flowering plants', 'Principles of inheritance', 'Molecular basis of inheritance',
            'Ecosystem', 'Biodiversity and conservation')),
        jsonb_build_object('family', 'neet', 'subject', 'Zoology', 'topics', jsonb_build_array(
            'Animal kingdom', 'Structural organisation in animals', 'Digestion and absorption',
            'Breathing and exchange of gases', 'Body fluids and circulation', 'Excretory products',
            'Locomotion and movement', 'Neural control', 'Chemical coordination', 'Human reproduction',
            'Reproductive health', 'Evolution', 'Human health and disease', 'Biotechnology')),
        jsonb_build_object('family', 'upsc', 'subject', 'Polity', 'topics', jsonb_build_array(
            'Fundamental rights', 'Directive principles', 'Parliament', 'Judiciary', 'Federalism', 'Constitutional bodies')),
        jsonb_build_object('family', 'upsc', 'subject', 'History', 'topics', jsonb_build_array(
            'Ancient India', 'Medieval India', 'Modern India', 'Art and culture', 'World history')),
        jsonb_build_object('family', 'upsc', 'subject', 'Geography', 'topics', jsonb_build_array(
            'Indian geography', 'Rivers and drainage', 'Climate', 'Agriculture', 'Physical geography', 'Environment and ecology')),
        jsonb_build_object('family', 'upsc', 'subject', 'Economy', 'topics', jsonb_build_array(
            'Monetary policy', 'Inflation', 'National income and trade', 'Banking', 'Budget and taxation')),
        jsonb_build_object('family', 'ssc', 'subject', 'Quantitative aptitude', 'topics', to_jsonb(v_quant)),
        jsonb_build_object('family', 'ssc', 'subject', 'English', 'topics', jsonb_build_array(
            'Vocabulary', 'Synonyms', 'Antonyms', 'Grammar', 'Reading comprehension', 'Error spotting', 'Sentence improvement')),
        jsonb_build_object('family', 'ssc', 'subject', 'Reasoning', 'topics', jsonb_build_array(
            'Number series', 'Analogy', 'Coding-decoding', 'Blood relations', 'Direction sense', 'Syllogism')),
        jsonb_build_object('family', 'ssc', 'subject', 'General awareness', 'topics', jsonb_build_array(
            'Static GK', 'Current affairs', 'Indian polity', 'History', 'Geography', 'Science')),
        jsonb_build_object('family', 'banking', 'subject', 'Quantitative aptitude', 'topics', jsonb_build_array(
            'Percentages', 'Averages', 'Number series', 'Data interpretation', 'Simplification', 'Time and work',
            'Simple and compound interest', 'Profit and loss')),
        jsonb_build_object('family', 'banking', 'subject', 'English', 'topics', jsonb_build_array(
            'Vocabulary', 'Reading comprehension', 'Cloze test', 'Error spotting', 'Sentence rearrangement',
            'Synonyms', 'Antonyms')),
        jsonb_build_object('family', 'banking', 'subject', 'Reasoning', 'topics', jsonb_build_array(
            'Puzzles', 'Seating arrangement', 'Syllogism', 'Inequality', 'Coding-decoding', 'Blood relations', 'Number series')),
        jsonb_build_object('family', 'banking', 'subject', 'Banking awareness', 'topics', jsonb_build_array(
            'Banking terms', 'Monetary policy', 'RBI and financial institutions', 'Current affairs')));

    for v_def in select * from jsonb_array_elements(v_defs)
    loop
        v_order := v_order + 1;

        insert into subjects (tenant_id, family, name, display_order)
        values (p_tenant_id, v_def ->> 'family', v_def ->> 'subject', v_order)
        on conflict (tenant_id, family, lower(name)) where deleted_at is null do nothing;

        select s.id into v_subject_id
        from subjects s
        where s.tenant_id = p_tenant_id
          and s.family = v_def ->> 'family'
          and lower(s.name) = lower(v_def ->> 'subject')
          and s.deleted_at is null;

        insert into topics (tenant_id, subject_id, name, display_order)
        select p_tenant_id, v_subject_id, t.name, t.ordinality::integer
        from jsonb_array_elements_text(v_def -> 'topics') with ordinality as t(name, ordinality)
        on conflict (subject_id, lower(name)) where deleted_at is null do nothing;
    end loop;
end;
$$;
